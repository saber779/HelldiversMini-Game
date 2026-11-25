using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace MiniHelldivers
{
    public enum GameAction
    {
        Forward, Backward, Left, Right, Sprint, Jump, Dive, Crouch, Prone,
        Fire, Aim, Reload, Primary, Secondary, Tactical, Grenade, Melee, Stim, Interact, Map, Stratagem
    }

    // One binding source for movement, combat and UI hints. Escape remains a fixed menu key.
    public static class GameSettings
    {
        public static readonly GameAction[] Actions = (GameAction[])Enum.GetValues(typeof(GameAction));
        private static readonly KeyCode[] Defaults = {
            KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D, KeyCode.LeftShift, KeyCode.Space,
            KeyCode.Z, KeyCode.C, KeyCode.X, KeyCode.Mouse0, KeyCode.Mouse1, KeyCode.R,
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.G,
            KeyCode.F, KeyCode.E, KeyCode.M, KeyCode.LeftControl
        };
        private static readonly string[] Labels = {
            "向前移动", "向后移动", "向左移动", "向右移动", "奔跑 / 飞扑后起身", "跳跃",
            "飞扑", "蹲姿", "匍匐", "射击 / 投掷", "瞄准 / 投掷瞄准", "换弹",
            "主武器", "副武器", "战术武器", "切换投掷物", "肘击", "急救针", "交互", "全地图", "输入战备指令"
        };
        private static readonly KeyCode[] bindings = new KeyCode[Defaults.Length];
        private static bool loaded;
        private const string Prefix = "MiniHelldivers.Binding.";

        public static float NormalSensitivity
        {
            get { return Mathf.Clamp(PlayerPrefs.GetFloat("MiniHelldivers.NormalSensitivity", .55f), .05f, 1f); }
            set { SetFloat("MiniHelldivers.NormalSensitivity", Mathf.Clamp(value, .05f, 1f), .55f); }
        }
        public static float AimSensitivity
        {
            get { return Mathf.Clamp(PlayerPrefs.GetFloat("MiniHelldivers.AimSensitivity", .35f), .05f, 1f); }
            set { SetFloat("MiniHelldivers.AimSensitivity", Mathf.Clamp(value, .05f, 1f), .35f); }
        }
        private static void SetFloat(string name, float value, float fallback)
        {
            if (!Mathf.Approximately(PlayerPrefs.GetFloat(name, fallback), value)) PlayerPrefs.SetFloat(name, value);
        }
        private static void Load()
        {
            if (loaded) return;
            var seen = new HashSet<KeyCode>();
            bool valid = true;
            foreach (GameAction action in Actions)
            {
                KeyCode key = (KeyCode)PlayerPrefs.GetInt(Prefix + action, (int)Defaults[(int)action]);
                if (!IsAllowed(key) || !seen.Add(key)) valid = false;
                KeyCode alias = Alias(key);
                if (alias != KeyCode.None && !seen.Add(alias)) valid = false;
                bindings[(int)action] = key;
            }
            if (!valid) Array.Copy(Defaults, bindings, Defaults.Length);
            loaded = true;
        }
        public static KeyCode Binding(GameAction action) { Load(); return bindings[(int)action]; }
        public static string Label(GameAction action) { return Labels[(int)action]; }
        public static string Hint(GameAction action) { return KeyName(Binding(action)); }
        public static bool IsAllowed(KeyCode key)
        {
            return key != KeyCode.None && key != KeyCode.Escape && key != KeyCode.Return
                && key != KeyCode.KeypadEnter && key != KeyCode.UpArrow && key != KeyCode.DownArrow
                && key != KeyCode.LeftArrow && key != KeyCode.RightArrow && Enum.IsDefined(typeof(KeyCode), key);
        }
        public static bool TryBind(GameAction action, KeyCode key, out string message)
        {
            Load();
            if (!IsAllowed(key)) { message = "此键用于菜单或战备方向，请选择其他按键。"; return false; }
            foreach (GameAction other in Actions)
                if (other != action && (bindings[(int)other] == key || Alias(bindings[(int)other]) == key
                    || Alias(key) == bindings[(int)other]))
                { message = "该按键已用于「" + Label(other) + "」。"; return false; }
            bindings[(int)action] = key;
            PlayerPrefs.SetInt(Prefix + action, (int)key);
            PlayerPrefs.Save();
            message = "已保存「" + Label(action) + "」：" + KeyName(key);
            return true;
        }
        private static KeyCode Alias(KeyCode key)
        {
            return key == KeyCode.LeftShift ? KeyCode.RightShift : key == KeyCode.RightShift ? KeyCode.LeftShift
                : key == KeyCode.LeftControl ? KeyCode.RightControl : key == KeyCode.RightControl ? KeyCode.LeftControl
                : key == KeyCode.LeftAlt ? KeyCode.RightAlt : key == KeyCode.RightAlt ? KeyCode.LeftAlt : KeyCode.None;
        }
        internal static LanInput? RemoteInput;
        internal readonly struct InputScope : IDisposable
        {
            private readonly LanInput? previous;
            internal InputScope(LanInput? input) { previous = RemoteInput; RemoteInput = input; }
            public void Dispose() { RemoteInput = previous; }
        }
        public static bool Held(GameAction action)
        {
            if (RemoteInput.HasValue) return RemoteInput.Value.Held(action);
            KeyCode key = Binding(action), alias = Alias(key);
            return Input.GetKey(key) || (alias != KeyCode.None && Input.GetKey(alias));
        }
        public static bool Down(GameAction action)
        {
            if (RemoteInput.HasValue) return RemoteInput.Value.Down(action);
            KeyCode key = Binding(action), alias = Alias(key);
            return Input.GetKeyDown(key) || (alias != KeyCode.None && Input.GetKeyDown(alias));
        }
        public static bool Moving { get { return Held(GameAction.Forward) || Held(GameAction.Backward) || Held(GameAction.Left) || Held(GameAction.Right); } }
        public static void ResetBindings()
        {
            Array.Copy(Defaults, bindings, Defaults.Length); loaded = true;
            foreach (GameAction action in Actions) PlayerPrefs.DeleteKey(Prefix + action);
            PlayerPrefs.Save();
        }
        public static void Save() { PlayerPrefs.Save(); }
        internal static void Reload() { loaded = false; Load(); }
        public static string FormatHints(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            text = text.Replace("Shift + W", Hint(GameAction.Sprint) + " + " + Hint(GameAction.Forward))
                .Replace("W / A / S / D", Hint(GameAction.Forward) + " / " + Hint(GameAction.Left) + " / " + Hint(GameAction.Backward) + " / " + Hint(GameAction.Right))
                .Replace("1 / 2 / 3", Hint(GameAction.Primary) + " / " + Hint(GameAction.Secondary) + " / " + Hint(GameAction.Tactical));
            foreach (GameAction action in Actions)
            {
                string old = KeyName(Defaults[(int)action]), updated = Hint(action);
                if (old == updated) continue;
                // Match a complete key token, so a remapped S cannot corrupt "Space".
                text = Regex.Replace(text, @"(按(?:住)?\s+)" + Regex.Escape(old) + @"(?![A-Za-z0-9])",
                    match => match.Groups[1].Value + "\u0003" + (int)action + "\u0004")
                    .Replace("[" + old + "]", "[\u0003" + (int)action + "\u0004]");
            }
            foreach (GameAction action in Actions)
                text = text.Replace("\u0003" + (int)action + "\u0004", Hint(action));
            return text.Replace("Ctrl +", Hint(GameAction.Stratagem) + " +").Replace("C 蹲姿", Hint(GameAction.Crouch) + " 蹲姿")
                .Replace("X 匍匐", Hint(GameAction.Prone) + " 匍匐").Replace("Space 跳跃", Hint(GameAction.Jump) + " 跳跃")
                .Replace("鼠标右键", "\u0001").Replace("右键", "\u0001").Replace("\u0001", Hint(GameAction.Aim))
                .Replace("鼠标左键", "\u0002").Replace("左键", "\u0002").Replace("\u0002", Hint(GameAction.Fire));
        }
        public static string KeyName(KeyCode key)
        {
            if ((int)key >= (int)KeyCode.Alpha0 && (int)key <= (int)KeyCode.Alpha9) return ((int)key - (int)KeyCode.Alpha0).ToString();
            switch (key)
            {
                case KeyCode.Mouse0: return "鼠标左键";
                case KeyCode.Mouse1: return "鼠标右键";
                case KeyCode.Mouse2: return "鼠标中键";
                case KeyCode.Mouse3: return "鼠标侧键 1";
                case KeyCode.Mouse4: return "鼠标侧键 2";
                case KeyCode.LeftShift: case KeyCode.RightShift: return "Shift";
                case KeyCode.LeftControl: case KeyCode.RightControl: return "Ctrl";
                case KeyCode.LeftAlt: case KeyCode.RightAlt: return "Alt";
                case KeyCode.Space: return "空格";
                default: return key.ToString();
            }
        }
    }
}
