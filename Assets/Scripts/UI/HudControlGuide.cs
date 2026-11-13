using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class HudController
    {
        private static readonly GameAction[][] guideActions = {
            new[] { GameAction.Forward, GameAction.Sprint, GameAction.Jump, GameAction.Dive, GameAction.Crouch, GameAction.Prone },
            new[] { GameAction.Fire, GameAction.Aim, GameAction.Reload, GameAction.Primary, GameAction.Secondary, GameAction.Tactical, GameAction.Melee },
            new[] { GameAction.Grenade, GameAction.Stratagem },
            new[] { GameAction.Stim, GameAction.Interact, GameAction.Map }
        };
        private static readonly string[] guideTitles = { "移动与姿态", "武器与战斗", "投掷与战备", "生存与任务" };

        // Build from the same bindings read by gameplay, including compound actions.
        internal static string ControlGuideKeys(GameAction action)
        {
            if (action == GameAction.Forward) return GameSettings.Hint(action) + " / " + GameSettings.Hint(GameAction.Backward)
                + " / " + GameSettings.Hint(GameAction.Left) + " / " + GameSettings.Hint(GameAction.Right);
            return GameSettings.Hint(action);
        }
        internal static string ControlGuideDescription(GameAction action)
        {
            switch (action)
            {
                case GameAction.Forward: return "前 / 后 / 左 / 右移动；移动鼠标转向并观察周围。";
                case GameAction.Sprint: return "按住奔跑并消耗体力。飞扑后按住此键 + " + GameSettings.Hint(GameAction.Forward) + " 起身前进。";
                case GameAction.Jump: return "跳跃；留意悬崖和地洞，落入地洞会死亡并重新部署。";
                case GameAction.Dive: return "朝移动方向飞扑并消耗体力，落地保持匍匐。";
                case GameAction.Crouch: return (PlayerStanceSettings.CrouchHold ? "按住蹲下，松开恢复。" : "按一次蹲下，再按一次恢复。") + "可在「操作」中修改为按住或切换。";
                case GameAction.Prone: return (PlayerStanceSettings.ProneHold ? "按住匍匐，松开恢复。" : "按一次匍匐，再按一次恢复。") + "低姿态便于利用掩体。";
                case GameAction.Fire: return "射击；装备手雷或战备信标时，按下投掷。榴弹会下坠，注意射程和掩体。";
                case GameAction.Aim: return "按住瞄准。持手雷或信标时按住可预览投掷轨迹，再按 " + GameSettings.Hint(GameAction.Fire) + " 丢出。";
                case GameAction.Reload: return "更换弹匣；换弹期间无法开火，先找掩体。";
                case GameAction.Primary: return "切换主武器；鼠标滚轮也可轮换已取得的武器。";
                case GameAction.Secondary: return "切换副武器，主武器空仓时可应急。";
                case GameAction.Tactical: return "切换战术武器。先输入武器仓指令，投掷信标，再到落下的武器仓按 " + GameSettings.Hint(GameAction.Interact) + " 取得。";
                case GameAction.Melee: return "肘击近身敌人，消耗体力。";
                case GameAction.Grenade: return "装备投掷物，再次按下切换种类；按 " + GameSettings.Hint(GameAction.Primary) + " 或 " + GameSettings.Hint(GameAction.Secondary) + " 返回枪械。";
                case GameAction.Stratagem: return "按住后输入方向：↑ " + GameSettings.Hint(GameAction.Forward) + " / ← " + GameSettings.Hint(GameAction.Left)
                    + " / ↓ " + GameSettings.Hint(GameAction.Backward) + " / → " + GameSettings.Hint(GameAction.Right)
                    + "，也可用方向键。相同前缀会保留全部候选；完成后松开并投掷信标，未完成时松开取消。";
                case GameAction.Stim: return "使用急救针恢复生命，注意剩余数量；可用补给补充消耗品。";
                case GameAction.Interact: return "靠近补给、战术武器仓或任务交互点，按屏幕提示操作。地图中「补 / 讯 / 截」是可选事件；「材」回收材料，「遗」取回阵亡物资，「改」打开现场改装台，「断」破坏据点供电或信息素节点。物资包80格，每局最多两项改装；拆除不退材料。";
                case GameAction.Map: return "打开 / 关闭全地图，鼠标选择路线；地图不会暂停战斗。140米内持续瞄准据点2.5秒完成侦察，揭示弱点、巡逻方向和断供节点。右上角小地图显示附近敌人，较大红点代表重型或精英。ESC暂停菜单可请求提前撤离：未完成主线只带回60%携带材料，仍需呼叫信标、等待接应和登舰。死亡掉落一半，重新部署后可取回；落地物资不会自动结算。";
                default: return "";
            }
        }
        private float GuideTextHeight(string text, float width)
        { return bodyStyle.CalcHeight(new GUIContent(text), Mathf.Max(80f, width)); }
        private float ControlGuideHeight(float width)
        { return LayoutControlGuide(width, false); }
        private void DrawControlGuide(float width)
        { LayoutControlGuide(width, true); }
        private float LayoutControlGuide(float width, bool draw)
        {
            float textWidth = width - 44f, y = 8f;
            const string intro = "新兵操作手册 · 显示当前按键，改键后会同步更新。\nEsc 逐级返回，回到暂停菜单后再按 Esc 继续行动。";
            float introHeight = GuideTextHeight(intro, textWidth);
            if (draw) GUI.Label(new Rect(18f, y, textWidth, introHeight), intro, bodyStyle);
            y += introHeight + 18f;
            for (int section = 0; section < guideActions.Length; section++)
            {
                if (draw) GUI.Label(new Rect(18f, y, textWidth, 28f), guideTitles[section], subtitleStyle);
                y += 36f;
                foreach (GameAction action in guideActions[section])
                {
                    string keys = ControlGuideKeys(action), text = ControlGuideDescription(action);
                    float keyHeight = Mathf.Max(26f, GuideTextHeight(keys + "  ·  " + GameSettings.Label(action), textWidth - 20f));
                    float descriptionHeight = GuideTextHeight(text, textWidth - 20f);
                    float height = keyHeight + descriptionHeight + 20f;
                    if (draw)
                    {
                        DrawRect(new Rect(16f, y, width - 38f, height), new Color(.075f, .092f, .082f));
                        GUI.Label(new Rect(26f, y + 6f, textWidth - 20f, keyHeight), keys + "  ·  " + GameSettings.Label(action),
                            CachedStyle(320, bodyStyle, color: EquipmentGold));
                        GUI.Label(new Rect(26f, y + keyHeight + 10f, textWidth - 20f, descriptionHeight), text, bodyStyle);
                    }
                    y += height + 8f;
                }
                y += 12f;
            }
            string survival = "浅水可涉水通过，水越深移速越慢；深水会逐渐溺水。战术武器仓、任务目标、虫巢和工厂可在地图中查找。";
            float survivalHeight = GuideTextHeight(survival, textWidth);
            if (draw) GUI.Label(new Rect(18f, y, textWidth, survivalHeight), survival, bodyStyle);
            return y + survivalHeight + 18f;
        }
    }
}
