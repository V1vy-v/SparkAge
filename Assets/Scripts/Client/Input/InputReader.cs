using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SparkAge.Client.Controls
{
    /// <summary>
    /// 输入适配层：上层只读这里的语义属性，不直接碰 Input System（也不碰旧 Input Manager）。
    /// 想改键位 / 接手柄时只改这个类。
    /// </summary>
    public sealed class InputReader
    {
        //================ 鼠标 =================
        /// <summary>指针屏幕坐标</summary>
        public Vector2 PointerPosition =>
            Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        /// <summary>左键按下（选中）</summary>
        public bool SelectPressed => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        /// <summary>右键按下（下达指令）</summary>
        public bool CommandPressed => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;

        /// <summary>中键按住（拖拽视角）</summary>
        public bool PanHeld => Mouse.current != null && Mouse.current.middleButton.isPressed;

        /// <summary>本帧鼠标位移，量级对齐旧 Input.GetAxis("Mouse X/Y")</summary>
        public Vector2 PanDelta =>
            Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.08f : Vector2.zero;

        /// <summary>滚轮增量，量级对齐旧 Input.GetAxis("Mouse ScrollWheel")</summary>
        public float ScrollDelta =>
            Mouse.current != null ? Mouse.current.scroll.ReadValue().y / 1200f : 0f;

        //================ 键盘 =================
        /// <summary>空格：结束回合</summary>
        public bool EndPhasePressed => Pressed(Keyboard.current?.spaceKey);

        /// <summary>F：建城</summary>
        public bool FoundCityPressed => Pressed(Keyboard.current?.fKey);

        /// <summary>1：造移民</summary>
        public bool BuildSettlerPressed => Pressed(Keyboard.current?.digit1Key);

        /// <summary>2：造战士</summary>
        public bool BuildWarriorPressed => Pressed(Keyboard.current?.digit2Key);

        /// <summary>Esc：暂停 / 继续（只有主机响应）</summary>
        public bool PausePressed => Pressed(Keyboard.current?.escapeKey);

        /// <summary>F9：调试 — 让所有 AI 出局，用于验证结算（只有主机响应）</summary>
        public bool DebugEliminateAiPressed => Pressed(Keyboard.current?.f9Key);

        private static bool Pressed(KeyControl key) => key != null && key.wasPressedThisFrame;
    }
}
