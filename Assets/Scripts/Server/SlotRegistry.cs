using SparkAge.Core;
using SparkAge.Core.Save;
using SparkAge.Protocol;
using System;
using System.Collections.Generic;

namespace SparkAge.Server
{
    /// <summary>
    /// 房间槽位表：连接 ↔ 槽位 ↔ 玩家 id 的唯一映射。
    /// 服务端只认这里的映射，客户端自称的身份一律不采信。
    /// </summary>
    public class SlotRegistry
    {
        private readonly int[] slotConns = new int[ConfigIds.MaxPlayers];
        private readonly string[] slotTokens = new string[ConfigIds.MaxPlayers];
        private readonly SlotData[] slots = new SlotData[ConfigIds.MaxPlayers];

        public SlotData[] Slots => slots;

        public SlotRegistry()
        {
            Reset();
        }

        /// <summary>清空整张表（新会话 / 退出房间）</summary>
        public void Reset()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].PlayerId = i + 1;
                slots[i].Reset();
                slotConns[i] = -1;
                slotTokens[i] = null;
            }
        }

        /// <summary>客户端收到服务端下发的槽位表后整表覆盖</summary>
        public void ApplyState(SlotData[] incoming)
        {
            if (incoming == null || incoming.Length != slots.Length)
                return;

            for (int i = 0; i < slots.Length; i++)
                slots[i] = incoming[i];
        }

        /// <summary>连接 → 玩家 id；找不到返回 0</summary>
        public int PlayerIdOf(int connectionId)
        {
            int idx = IndexOf(connectionId);
            return idx < 0 ? 0 : slots[idx].PlayerId;
        }

        /// <summary>连接 → 槽位索引；找不到返回 -1</summary>
        public int IndexOf(int connectionId)
        {
            if (connectionId < 0)
                return -1;

            for (int i = 0; i < slotConns.Length; i++)
            {
                if (slotConns[i] == connectionId)
                    return i;
            }

            return -1;
        }

        /// <summary>占用一个空槽位（新玩家加入）。读档房间里保留存档中的名字与角色，只绑定连接。</summary>
        public bool TryAssign(int connectionId, string name, string token, out SlotData slot)
        {
            slot = default;

            int idx = FirstJoinableSlot();
            if (idx < 0)
                return false;

            if (slots[idx].Locked)
            {
                // 读档房间：身份来自存档，玩家只负责"坐进来"
                slotConns[idx] = connectionId;
                slots[idx].Ready = false;
            }
            else
            {
                slots[idx].Assign(name);
                slotConns[idx] = connectionId;
            }

            slotTokens[idx] = token;
            slot = slots[idx];
            return true;
        }

        /// <summary>断线：只解除连接占用，保留玩家身份与令牌，等它重连回来</summary>
        public bool MarkDisconnected(int connectionId)
        {
            int idx = IndexOf(connectionId);
            if (idx < 0)
                return false;

            slotConns[idx] = -1;
            slots[idx].Ready = false;
            return true;
        }

        /// <summary>重连：按令牌找回原来的槽位并重新绑定连接</summary>
        public bool TryReconnect(string token, int connectionId, out SlotData slot)
        {
            return TryReconnect(token, connectionId, out slot, out _);
        }

        /// <summary>
        /// 重连：按令牌找回槽位。若该槽位还绑着一条旧连接（旧连接尚未被服务端判定断开），
        /// 直接把槽位改绑到新连接，并通过 <paramref name="replacedConnectionId"/> 告诉调用方踢掉它。
        /// 否则会出现"令牌对、但槽位仍被占用 → 拒绝 → 客户端再连"的死循环。
        /// </summary>
        public bool TryReconnect(string token, int connectionId, out SlotData slot, out int replacedConnectionId)
        {
            slot = default;
            replacedConnectionId = -1;

            if (string.IsNullOrEmpty(token))
                return false;

            for (int i = 0; i < slots.Length; i++)
            {
                if (slotTokens[i] != token)
                    continue;

                if (slotConns[i] >= 0 && slotConns[i] != connectionId)
                    replacedConnectionId = slotConns[i];

                slotConns[i] = connectionId;
                slot = slots[i];
                return true;
            }

            return false;
        }

        /// <summary>该连接是否已经占着某个槽位（防止重复分配）</summary>
        public bool HasConnection(int connectionId) => IndexOf(connectionId) >= 0;

        /// <summary>
        /// 第一个能坐人的槽位：没被连接占用，且不是"存档里锁定的 AI"。
        /// 新开局的槽位都是 AI 占位，人进来就顶替掉。
        /// </summary>
        public int FirstJoinableSlot()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slotConns[i] >= 0)
                    continue;

                if (slots[i].Locked && slots[i].isAI)
                    continue;

                // 已经绑定过玩家（有令牌）的槽位留给它重连，不能被新人顶替
                if (!string.IsNullOrEmpty(slotTokens[i]))
                    continue;

                return i;
            }

            return -1;
        }

        /// <summary>用存档里的玩家表初始化槽位（读档房间）：信息锁定，人类需要重新准备</summary>
        public void LoadFromSnapshot(IReadOnlyList<PlayerSnapshot> players)
        {
            Reset();

            if (players == null)
                return;

            int count = Math.Min(players.Count, slots.Length);

            for (int i = 0; i < count; i++)
            {
                var player = players[i];

                slots[i].PlayerId = player.Id;
                slots[i].Name = string.IsNullOrEmpty(player.Name) ? "AI" : player.Name;
                slots[i].CharacterId = player.CharacterId;
                slots[i].isAI = player.IsAi;
                slots[i].Ready = player.IsAi;   // AI 恒就绪，人类等重新点准备
                slots[i].Locked = true;
                slotConns[i] = -1;
                slotTokens[i] = null;
            }
        }

        public bool TrySetReady(int connectionId, bool ready)
        {
            int idx = IndexOf(connectionId);
            if (idx < 0)
                return false;

            slots[idx].Ready = ready;
            return true;
        }

        public bool TrySetCharacter(int connectionId, int characterId)
        {
            int idx = IndexOf(connectionId);
            if (idx < 0)
                return false;

            // 读档房间：角色来自存档，不允许改
            if (slots[idx].Locked)
                return false;

            slots[idx].CharacterId = characterId;
            return true;
        }

        /// <summary>该角色是否已被其他槽位选走（0 = 随机，不算占用）</summary>
        public bool IsCharacterTaken(int characterId)
        {
            if (characterId == 0)
                return false;

            foreach (var slot in slots)
            {
                if (slot.CharacterId == characterId)
                    return true;
            }

            return false;
        }

        /// <summary>人类槽位是否全部就绪（读档房间还要求所有人类都已加入）；AI 空位恒为已准备</summary>
        public bool AllHumansReady()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].isAI)
                    continue;

                if (slotConns[i] < 0)
                    return false;

                if (!slots[i].Ready)
                    return false;
            }

            return true;
        }

        /// <summary>把没选角色的槽位随机分配成不重复的角色</summary>
        public void FillRandomCharacters(System.Random random, System.Collections.Generic.IReadOnlyList<int> selectableIds)
        {
            var available = new System.Collections.Generic.List<int>(selectableIds);

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].CharacterId != 0)
                    available.Remove(slots[i].CharacterId);
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].CharacterId != 0 || available.Count == 0)
                    continue;

                int pick = random.Next(available.Count);
                slots[i].CharacterId = available[pick];
                available.RemoveAt(pick);
            }
        }

        /// <summary>该玩家是否在线（AI 恒为在线）</summary>
        public bool IsPlayerOnline(int playerId)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].PlayerId != playerId)
                    continue;

                if (slots[i].isAI)
                    return true;

                return slotConns[i] >= 0;
            }

            return false;
        }

        /// <summary>连接断开且不再等待重连：彻底释放槽位</summary>
        public bool Release(int connectionId)
        {
            int idx = IndexOf(connectionId);
            if (idx < 0)
                return false;

            slotConns[idx] = -1;
            slotTokens[idx] = null;
            slots[idx].Reset();
            return true;
        }
    }
}
