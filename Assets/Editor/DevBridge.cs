#if UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

/// <summary>
/// 开发用编辑器桥：在编辑器进程内监听 127.0.0.1 的随机端口，
/// 让外部脚本（AI / CLI）能直接驱动正在运行的编辑器，而不必再启一个 Unity 进程抢工程锁。
///
/// 安全约束：
/// - 只绑定回环地址，不对外网开放；
/// - 每条命令必须带本次会话的随机 token（写在 Library/DevBridge/endpoint.txt，Library 已被 git 忽略）；
/// - 仅编辑器内编译，不进入任何构建产物。
///
/// 协议：一行 "token|command args"，回一行 "OK ..." 或 "ERR ..."（换行转义成 \n）。
/// 命令：ping / errors / refresh / tests [过滤名] / menuitem [菜单路径]
/// </summary>
[InitializeOnLoad]
public static class DevBridge
{
    private const string EndpointDir = "Library/DevBridge";
    private const string EndpointFile = EndpointDir + "/endpoint.txt";
    private const int MaxErrors = 120;

    private static TcpListener listener;
    private static Thread acceptThread;
    private static string token;
    private static bool initialized;

    private static readonly ConcurrentQueue<Request> queue = new ConcurrentQueue<Request>();
    private static readonly List<string> errors = new List<string>();
    private static readonly object errorLock = new object();

    // 主线程状态缓存：ping 直接读缓存，避免主线程忙（编译/Domain Reload）时把客户端堵住
    private static volatile bool cachedCompiling;
    private static volatile bool cachedPlaying;
    private static string cachedVersion = "";
    private static int pumpTicks;
    private static int acceptedCount;

    private static TaskCompletionSource<string> pendingTest;
    private static TestCallbacks testCallbacks;

    private sealed class Request
    {
        public string Command;
        public string[] Args;
        public TaskCompletionSource<string> Completion;
    }

    static DevBridge()
    {
        AssemblyReloadEvents.beforeAssemblyReload += StopForReload;
        EditorApplication.quitting += StopForQuit;
    }

    /// <summary>主线程启动点：用 InitializeOnLoadMethod 保证 update 订阅确实挂上</summary>
    [InitializeOnLoadMethod]
    private static void Boot()
    {
        Initialize();

        EditorApplication.update -= Pump;
        EditorApplication.update += Pump;

        Debug.Log("[DevBridge] main-thread pump registered");
    }

    private static void Initialize()
    {
        if (initialized)
            return;

        initialized = true;

        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;

        try
        {
            token = Guid.NewGuid().ToString("N");
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();

            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            Directory.CreateDirectory(EndpointDir);
            File.WriteAllText(EndpointFile, $"port={port}\ntoken={token}\nunity={Application.unityVersion}\n");

            acceptThread = new Thread(AcceptLoop)
            {
                IsBackground = true,
                Name = "SparkAge.DevBridge"
            };
            acceptThread.Start();

            Debug.Log($"[DevBridge] listening on 127.0.0.1:{port}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[DevBridge] 启动失败：{e.Message}");
        }
    }

    /// <summary>域重载：只关监听，端点文件留着（新域会覆写），避免中间态没有端点</summary>
    private static void StopForReload()
    {
        CloseListener();
    }

    /// <summary>编辑器退出：关监听并清掉端点文件</summary>
    private static void StopForQuit()
    {
        CloseListener();

        try
        {
            if (File.Exists(EndpointFile))
                File.Delete(EndpointFile);
        }
        catch
        {
            // 忽略
        }
    }

    private static void CloseListener()
    {
        try
        {
            listener?.Stop();
        }
        catch
        {
            // 退出阶段忽略
        }

        listener = null;
        acceptThread = null;
        initialized = false;
    }

    //================ 网络 =================

    private static void AcceptLoop()
    {
        while (true)
        {
            TcpClient client;

            try
            {
                TcpListener current = listener;
                if (current == null)
                    return;

                client = current.AcceptTcpClient();
            }
            catch
            {
                return;
            }

            ThreadPool.QueueUserWorkItem(_ => Handle(client));
        }
    }

    private static void Handle(TcpClient client)
    {
        try
        {
            using (client)
            using (NetworkStream stream = client.GetStream())
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.AutoFlush = true;

                string line = reader.ReadLine();
                string response = Dispatch(line);
                writer.WriteLine(Escape(response));
            }
        }
        catch (Exception e)
        {
            try
            {
                using (NetworkStream s = client.GetStream())
                using (var w = new StreamWriter(s, new UTF8Encoding(false)) { AutoFlush = true })
                    w.WriteLine(Escape("ERR " + e.Message));
            }
            catch
            {
                // 连接已断，忽略
            }
        }
    }

    /// <summary>在工作线程解析命令，然后丢到主线程执行</summary>
    private static string Dispatch(string line)
    {
        if (string.IsNullOrEmpty(line))
            return "ERR empty";

        int split = line.IndexOf('|');
        if (split <= 0)
            return "ERR missing token";

        string givenToken = line.Substring(0, split);
        if (!string.Equals(givenToken, token, StringComparison.Ordinal))
            return "ERR bad token";

        string body = line.Substring(split + 1).Trim();
        if (body.Length == 0)
            return "ERR empty command";

        string[] parts = body.Split(' ');

        // ping 不进队列：主线程卡住时也要能探活
        if (string.Equals(parts[0], "ping", StringComparison.OrdinalIgnoreCase))
        {
            string version = cachedVersion.Length > 0 ? cachedVersion : Application.unityVersion;
            return $"OK unity={version} compiling={cachedCompiling} playing={cachedPlaying}";
        }

        // stats 也不进队列：用来判断主线程泵是否在跑
        if (string.Equals(parts[0], "stats", StringComparison.OrdinalIgnoreCase))
            return $"OK pumpTicks={pumpTicks} queued={queue.Count} accepted={acceptedCount} errors={errors.Count}";

        var request = new Request
        {
            Command = parts[0].ToLowerInvariant(),
            Args = parts.Length > 1 ? parts[1..] : Array.Empty<string>(),
            Completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously)
        };

        queue.Enqueue(request);

        // 测试是异步命令，给更长的等待时间
        bool isTest = request.Command == "tests";
        bool finished = request.Completion.Task.Wait(TimeSpan.FromSeconds(isTest ? 300 : 60));
        return finished ? request.Completion.Task.Result : "ERR timeout";
    }

    private static void Pump()
    {
        pumpTicks++;
        cachedCompiling = EditorApplication.isCompiling;
        cachedPlaying = EditorApplication.isPlaying;
        if (cachedVersion.Length == 0)
            cachedVersion = Application.unityVersion;

        while (queue.TryDequeue(out Request request))
        {
            try
            {
                Execute(request);
            }
            catch (Exception e)
            {
                request.Completion.TrySetResult("ERR " + e.Message);
            }
        }
    }

    //================ 命令 =================

    private static void Execute(Request request)
    {
        switch (request.Command)
        {
            case "ping":
                request.Completion.TrySetResult(
                    $"OK unity={Application.unityVersion} compiling={EditorApplication.isCompiling} playing={EditorApplication.isPlaying}");
                break;

            case "errors":
                request.Completion.TrySetResult(TakeErrors());
                break;

            case "refresh":
                AssetDatabase.Refresh();
                request.Completion.TrySetResult($"OK refresh requested compiling={EditorApplication.isCompiling}");
                break;

            case "menuitem":
                if (request.Args.Length == 0)
                {
                    request.Completion.TrySetResult("ERR menuitem needs a path");
                    break;
                }

                bool ok = EditorApplication.ExecuteMenuItem(string.Join(" ", request.Args));
                request.Completion.TrySetResult(ok ? "OK executed" : "ERR menu not found");
                break;

            case "tests":
                StartTests(request);
                break;

            default:
                request.Completion.TrySetResult("ERR unknown command: " + request.Command);
                break;
        }
    }

    private static void StartTests(Request request)
    {
        if (pendingTest != null)
        {
            request.Completion.TrySetResult("ERR a test run is already in progress");
            return;
        }

        pendingTest = request.Completion;
        testCallbacks ??= new TestCallbacks();

        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        api.RegisterCallbacks(testCallbacks);

        var filter = new Filter { testMode = TestMode.EditMode };
        if (request.Args.Length > 0)
            filter.testNames = new[] { string.Join(" ", request.Args) };

        api.Execute(new ExecutionSettings(filter));
    }

    internal static void OnTestRunFinished(ITestResultAdaptor result)
    {
        TaskCompletionSource<string> pending = pendingTest;
        pendingTest = null;

        if (pending == null)
            return;

        var summary = new StringBuilder();
        summary.Append($"OK tests pass={result.PassCount} fail={result.FailCount} skip={result.SkipCount} duration={result.Duration:0.0}s");

        CollectFailures(result, summary);

        pending.TrySetResult(summary.ToString());
    }

    private static void CollectFailures(ITestResultAdaptor node, StringBuilder builder)
    {
        if (node.HasChildren)
        {
            foreach (var child in node.Children)
                CollectFailures(child, builder);

            return;
        }

        if (node.TestStatus == TestStatus.Failed)
            builder.Append($"\\nFAIL {node.Name}: {node.Message}");
    }

    private sealed class TestCallbacks : ICallbacks
    {
        public void RunStarted(ITestAdaptor testsToRun) { }
        public void RunFinished(ITestResultAdaptor result) => OnTestRunFinished(result);
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }
    }

    //================ 日志 =================

    private static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
            return;

        lock (errorLock)
        {
            errors.Add(type + ": " + condition);
            if (errors.Count > MaxErrors)
                errors.RemoveRange(0, errors.Count - MaxErrors);
        }
    }

    private static string TakeErrors()
    {
        lock (errorLock)
        {
            if (errors.Count == 0)
                return "OK no errors";

            string joined = string.Join("\\n", errors);
            errors.Clear();
            return "OK " + joined;
        }
    }

    private static string Escape(string text)
    {
        return text.Replace("\r", " ").Replace("\n", " ");
    }
}
#endif
