using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class HudController
    {
        private int loadoutPage, settingsTab;
        private bool settingsOpen, lanLeaveConfirmation;
        private static readonly string[] settingsTabs = { "操作", "音量", "按键", "显示", "按键讲解" };
        private GameAction? capturingBinding;
        private string bindingMessage;
        private readonly string[] loadoutPages = { "主副武器", "战术武器", "火力支援" };
        internal void OpenSettings(){settingsOpen=true;settingsTab=0;pauseScroll=Vector2.zero;}

        internal void ResetPauseMenu()
        {
            settingsOpen = false; capturingBinding = null; bindingMessage = null; pauseScroll = Vector2.zero;
            earlyExtractionConfirmation = lanLeaveConfirmation = false;
        }
        internal bool HandlePauseEscape()
        {
            if(earlyExtractionConfirmation){earlyExtractionConfirmation = lanLeaveConfirmation = false;return true;}
            if (lanLeaveConfirmation) { lanLeaveConfirmation = false; return true; }
            if (capturingBinding.HasValue) { capturingBinding = null; return true; }
            if (!settingsOpen) return false;
            if (settingsTab == 4) { settingsTab = 0; pauseScroll = Vector2.zero; return true; }
            settingsOpen = false; GameSettings.Save(); pauseScroll = Vector2.zero; return true;
        }

        private void DrawPagedLoadoutMenu()
        {
            Matrix4x4 savedMatrix = GUI.matrix;
            Color savedBackground = GUI.backgroundColor;
            float menuScale = Mathf.Min(1f, UiWidth / 960f, UiHeight / 640f);
            float canvasWidth = UiWidth / menuScale, canvasHeight = UiHeight / menuScale;
            GUI.matrix = savedMatrix * Matrix4x4.Scale(new Vector3(menuScale, menuScale, 1f));
            GUI.backgroundColor = new Color(.15f, .20f, .17f);

            DrawRect(new Rect(0, 0, canvasWidth, canvasHeight), new Color(.018f, .026f, .024f, .98f));
            float width = Mathf.Min(canvasWidth - 40f, 1480f), left = (canvasWidth - width) * .5f;
            DrawRect(new Rect(left, 24f, 4f, 58f), EquipmentGold);
            GUI.Label(new Rect(left + 18f, 16f, width - 220f, 46f), game.Lan.Online ? "个人行动配装" : "行动配装",
                CachedStyle(6, titleStyle, fontSize: 32));
            GUI.Label(new Rect(left+width-200f,25f,200f,38f),game.Lan.Hosting
                ? "队友已就绪：" + game.Lan.PreparedCount + " / " + (game.Lan.Count-1) : "03 / 配装",
                CachedStyle(421,centerStyle,fontSize:16,color:EquipmentGold));
            GUI.Label(new Rect(left + 18f, 62f, width - 18f, 26f), GameContent.GetFactionName(game.SelectedFaction)
                + " · " + GameContent.GetDifficulty(game.SelectedDifficulty).Name + " · " + MissionOperation.Name(game.SelectedMissionType)
                + (game.Lan.Online ? "    ·    武器和支援只应用于你自己的角色" : ""), smallStyle);
            float tabWidth = (width - 16f) / 3f;
            for (int i = 0; i < loadoutPages.Length; i++)
                if (GUI.Button(new Rect(left + i * (tabWidth + 8f), 96f, tabWidth, 40f), loadoutPages[i],
                    CachedStyle(60 + i, loadoutPage == i ? selectedButtonStyle : buttonStyle,
                        alignment: TextAnchor.MiddleCenter, padding: stanceButtonPadding, fontSize: 18, color: loadoutPage == i ? new Color(1f,.78f,.2f) : new Color(.86f,.9f,.84f)))) loadoutPage = i;
            Rect body = new Rect(left, 148f, width, Mathf.Max(220f, canvasHeight - 222f));
            GUI.BeginGroup(body);
            if (loadoutPage == 0) DrawBasicLoadout(body.size);
            else if (loadoutPage == 1) DrawTacticalLoadout(body.size);
            else DrawSupportPage(body.size);
            GUI.EndGroup();
            float bottom = canvasHeight - 60f;
            DrawRect(new Rect(left,bottom-8f,width,1f),new Color(.22f,.31f,.30f));
            GUIStyle back = CachedStyle(422,buttonStyle,fontSize:16,padding:stanceButtonPadding,alignment:TextAnchor.MiddleCenter);
            GUIStyle confirm = CachedStyle(423,selectedButtonStyle,fontSize:17,padding:stanceButtonPadding,alignment:TextAnchor.MiddleCenter);
            if (GUI.Button(new Rect(left, bottom, 150f, 44f), "← 返回落点", back)) game.OpenDeploymentMap();
            string summary = "1  " + GameContent.GetWeapon(game.SelectedPrimary).Name + "   ·   2  "
                + GameContent.GetWeapon(game.SelectedSecondary).Name + "\n3  "
                + GameContent.GetWeapon(game.SelectedTactical).Name + "   ·   火力支援 " + game.SelectedSupports.Count + "/4";
            GUI.Label(new Rect(left+166f,bottom+3f,width-390f,44f),summary,smallStyle);
            bool enabled = GUI.enabled;
            bool waiting = game.Lan.Hosting && game.Lan.PreparedCount < game.Lan.Count-1;
            GUI.enabled = enabled && !waiting;
            string launch = waiting ? "等待队友确认…" : game.Lan.Client ? "确认我的配装" : game.Lan.Hosting ? "确认并部署小队" : "确认部署";
            if (GUI.Button(new Rect(left+width-210f,bottom,210f,44f),launch,confirm)) game.ConfirmDeployment();
            GUI.enabled = enabled;
            GUI.matrix = savedMatrix; GUI.backgroundColor = savedBackground;
        }

        private void DrawBasicLoadout(Vector2 size) { DrawEquipmentBasic(size); }
        private void DrawTacticalLoadout(Vector2 size) { DrawEquipmentTactical(size); }
        private void DrawSupportPage(Vector2 size) { DrawEquipmentSupport(size); }

        private void DrawCompactWeaponCard(Rect rect, WeaponSlot slot, WeaponType type)
        {
            WeaponSpec spec = GameContent.GetWeapon(type);
            bool selected = game.GetSelectedWeapon(slot) == type;
            DrawRect(rect, selected ? new Color(.12f, .17f, .13f) : new Color(.045f, .06f, .053f));
            DrawBorder(rect, selected ? spec.Accent : new Color(.24f, .29f, .25f), selected ? 2f : 1f);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) game.SetSelectedWeapon(slot, type);
            float x = rect.x + 9f, width = rect.width - 18f;
            GUI.Label(new Rect(x, rect.y + 6f, width, 39f), spec.Name,
                CachedStyle(71, bodyStyle, fontSize: rect.width < 230f ? 14 : 16, fontStyle: FontStyle.Bold, color: selected ? spec.Accent : Color.white));
            GUI.Label(new Rect(x, rect.y + 46f, width, 36f), "伤害 " + Mathf.RoundToInt(spec.Damage * spec.PelletCount)
                + " · " + Mathf.RoundToInt(60f / spec.FireInterval) + " RPM\n穿甲 " + GameContent.GetArmorName(spec.Penetration)
                + " · 有效 " + WeaponBallistics.EffectiveRange(type) + "m", CachedStyle(72, smallStyle, fontSize: 12));
            float bars = rect.yMax - 63f;
            if (rect.height >= 200f) GUI.Label(new Rect(x, rect.y + 88f, width, rect.height - 159f), spec.Description, smallStyle);
            GUI.Label(new Rect(x, bars, width, 19f), "弹容量 " + spec.MagazineSize + " / " + spec.ReserveAmmo, CachedStyle(73, smallStyle, fontSize: 12));
            DrawBar(new Rect(x, bars + 20f, width, 5f), spec.MagazineSize / 150f, spec.Accent);
            GUI.Label(new Rect(x, bars + 28f, width, 18f), GameContent.GetRecoilDisplay(type), CachedStyle(74, smallStyle, fontSize: 12));
            DrawBar(new Rect(x, bars + 49f, width, 5f), GameContent.GetRecoilBarValue(type), new Color(.84f, .62f, .22f));
        }

        private void DrawPauseNavigation()
        {
            Matrix4x4 savedMatrix = GUI.matrix;
            Color savedBackground = GUI.backgroundColor;
            float menuScale = Mathf.Min(1f, UiWidth / 960f, UiHeight / 640f);
            float canvasWidth = UiWidth / menuScale, canvasHeight = UiHeight / menuScale;
            GUI.matrix = savedMatrix * Matrix4x4.Scale(new Vector3(menuScale, menuScale, 1f));
            GUI.backgroundColor = new Color(.15f, .20f, .17f);

            CaptureBindingEvent();
            DrawRect(new Rect(0, 0, canvasWidth, canvasHeight), new Color(.015f, .02f, .018f, .8f));
            Rect panel = GetPausePanelRect(new Vector2(canvasWidth, canvasHeight));
            DrawRect(panel, new Color(.05f, .062f, .058f, .98f)); DrawBorder(panel, new Color(.95f, .68f, .15f), 2f);
            GUI.BeginGroup(panel);
            GUI.Label(new Rect(24f, 18f, panel.width - 48f, 45f), settingsOpen ? "设置" : game.LanPaused ? "行动菜单 · 战局继续" : "行动暂停", CachedStyle(29, titleStyle, fontSize: 30));
            if (earlyExtractionConfirmation) DrawEarlyExtractionConfirmation(panel);
            else if (lanLeaveConfirmation)
            {
                GUI.Label(new Rect(24f,94f,panel.width-48f,84f),"放弃本局后，你的名额会释放，无法再接回这个角色。",bodyStyle);
                if (GUI.Button(new Rect(24f,182f,panel.width-48f,48f),"确认放弃本局",buttonStyle)) game.Lan.RequestLeave();
                if (GUI.Button(new Rect(24f,244f,panel.width-48f,48f),"取消",buttonStyle)) lanLeaveConfirmation = false;
            }
            else if (!settingsOpen)
            {
                GUI.Label(new Rect(24f, 76f, panel.width - 48f, 84f), "调整装备之外的操作偏好，请打开设置。\n飞扑落地后保持匍匐；按 "
                    + GameSettings.Hint(GameAction.Sprint) + " + " + GameSettings.Hint(GameAction.Forward) + " 起身。", bodyStyle);
                if (GUI.Button(new Rect(24f, 182f, panel.width - 48f, 48f), "继续行动", buttonStyle)) game.ResumeGame();
                if (GUI.Button(new Rect(24f, 246f, panel.width - 48f, 48f), "设置", buttonStyle)) { settingsOpen = true; pauseScroll = Vector2.zero; }
                bool remote = game.Lan.Client && game.Lan.InMission;
                if (GUI.Button(new Rect(24f,310f,panel.width-48f,48f),remote ? "返回联机大厅（保留状态）" : game.Lan.Hosting ? "解散房间" : "返回任务菜单",buttonStyle))
                {
                    if (remote) game.Lan.Suspend(); else game.ReturnToMenu();
                }
                if (remote)
                {
                    if (GUI.Button(new Rect(24f,374f,panel.width-48f,48f),"永久放弃本局…",buttonStyle)) lanLeaveConfirmation = true;
                }
                else
                {
                    bool oldEnabled=GUI.enabled;
                    GUI.enabled=oldEnabled && game.Mission!=null && game.Mission.Phase!=MissionPhase.ExtractionCode && game.Mission.Phase!=MissionPhase.ExtractionReady;
                    if(GUI.Button(new Rect(24f,374f,panel.width-48f,48f),"请求提前撤离…",buttonStyle))earlyExtractionConfirmation=true;
                    GUI.enabled=oldEnabled;
                }
                if (game.Lan.Hosting && GUI.Button(new Rect(24f,438f,panel.width-48f,48f),LateJoinLabel(),buttonStyle))
                    game.Lan.AllowLateJoin = !game.Lan.AllowLateJoin;
            }
            else
            {
                float tabWidth = (panel.width - 48f - 6f * (settingsTabs.Length - 1)) / settingsTabs.Length;
                for (int i = 0; i < settingsTabs.Length; i++)
                    if (GUI.Button(new Rect(24f + i * (tabWidth + 6f), 72f, tabWidth, 34f), settingsTabs[i],
                        CachedStyle(settingsTab == i ? 251 : 246, settingsTab == i ? selectedButtonStyle : buttonStyle,
                            fontSize:16,alignment:TextAnchor.MiddleCenter,padding:stanceButtonPadding)))
                    { settingsTab = i; capturingBinding = null; pauseScroll = Vector2.zero; }
                Rect viewport = new Rect(10f, 122f, panel.width - 20f, Mathf.Max(80f, panel.height - 182f));
                float width = viewport.width - 20f;
                float contentHeight = settingsTab == 4 ? ControlGuideHeight(width) : settingsTab == 2 ? 60f + GameSettings.Actions.Length * 38f : settingsTab == 3 ? 320f : 275f;
                pauseScroll = GUI.BeginScrollView(viewport, pauseScroll, new Rect(0, 0, width, contentHeight));
                if (settingsTab == 0)
                {
                    game.NormalSensitivity = DrawPauseSlider(width, 10f, "正常灵敏度", game.NormalSensitivity, false, 30);
                    game.AimSensitivity = DrawPauseSlider(width, 60f, "瞄准灵敏度", game.AimSensitivity, false, 31);
                    DrawStanceSetting(width, 118f, GameSettings.Hint(GameAction.Crouch) + " 蹲姿", true);
                    DrawStanceSetting(width, 178f, GameSettings.Hint(GameAction.Prone) + " 匍匐", false);
                }
                else if (settingsTab == 1)
                {
                    CombatAudio.MasterVolume = DrawPauseSlider(width, 10f, "游戏音量", CombatAudio.MasterVolume, true, 37);
                    CombatAudio.EffectsVolume = DrawPauseSlider(width, 64f, "战斗音效", CombatAudio.EffectsVolume, true, 78);
                    CombatAudio.AmbienceVolume = DrawPauseSlider(width, 118f, "环境音量", CombatAudio.AmbienceVolume, true, 79);
                    OperationMusic.MusicVolume = DrawPauseSlider(width, 172f, "行动音乐", OperationMusic.MusicVolume, true, 80);
                    GUI.Label(new Rect(16f, 226f, width - 32f, 45f), "音乐随行动阶段与交战变化；枪声、警报优先，修改自动保留。", smallStyle);
                }
                else if(settingsTab==2)
                {
                    GUI.Label(new Rect(16f, 0, width - 32f, 50f), bindingMessage ?? "点击按键后，按下新键。Esc 取消；方向键保留用于战备指令。", smallStyle);
                    for (int i = 0; i < GameSettings.Actions.Length; i++)
                    {
                        GameAction action = GameSettings.Actions[i]; float y = 56f + i * 38f;
                        GUI.Label(new Rect(16f, y + 3f, width * .56f, 28f), GameSettings.Label(action), smallStyle);
                        if (GUI.Button(new Rect(width * .59f, y, width * .41f - 16f, 32f), capturingBinding == action ? "请按新键…" : GameSettings.Hint(action),
                            CachedStyle(75, buttonStyle, fontSize: 14, alignment: TextAnchor.MiddleCenter, padding: stanceButtonPadding,
                                color: capturingBinding == action ? new Color(1f,.78f,.2f) : new Color(.86f,.9f,.84f))))
                        { capturingBinding = action; bindingMessage = null; }
                    }
                }
                else if (settingsTab == 3) DrawDisplaySettings(width);
                else DrawControlGuide(width);
                GUI.EndScrollView();
                GUIStyle footerStyle=CachedStyle(247,buttonStyle,fontSize:16,alignment:TextAnchor.MiddleCenter,padding:stanceButtonPadding);
                if (settingsTab != 4 && GUI.Button(new Rect(24f, panel.height - 48f, 126f, 32f), "恢复默认", footerStyle))
                { if(settingsTab==3){DisplaySettings.Reset();InterfaceScale=1f;displayMessage=null;}else RestoreSettingsDefaults();capturingBinding = null; }
                if (GUI.Button(new Rect(panel.width - 150f, panel.height - 48f, 126f, 32f), "返回", footerStyle))
                { if (settingsTab == 4) { settingsTab = 0; pauseScroll = Vector2.zero; } else settingsOpen = false; capturingBinding = null; GameSettings.Save(); }
            }
            GUI.EndGroup();
            GUI.matrix = savedMatrix; GUI.backgroundColor = savedBackground;
        }

        private void CaptureBindingEvent()
        {
            if (!capturingBinding.HasValue) return;
            Event evt = Event.current;
            KeyCode key;
            if (evt.type == EventType.KeyDown) key = evt.keyCode;
            else if (evt.type == EventType.MouseDown && evt.button <= 4) key = (KeyCode)((int)KeyCode.Mouse0 + evt.button);
            else return;
            if (key == KeyCode.Escape) capturingBinding = null;
            else if (GameSettings.TryBind(capturingBinding.Value, key, out bindingMessage)) capturingBinding = null;
            evt.Use();
        }

        private float DrawPauseSlider(float width, float y, string label, float value, bool percent, int styleKey)
        {
            float labelWidth = Mathf.Min(170f, (width - 32f) * .34f);
            GUI.Label(new Rect(16f, y, labelWidth, 26f), label, bodyStyle);
            float updated = GUI.HorizontalSlider(new Rect(16f + labelWidth, y + 4f, Mathf.Max(30f, width - 32f - labelWidth - 76f), 20f), value, percent ? 0f : .05f, 1f);
            GUI.Label(new Rect(width - 88f, y - 2f, 72f, 28f), percent ? Mathf.RoundToInt(updated * 100f) + "%" : updated.ToString("F2"),
                CachedStyle(styleKey, bodyStyle, alignment: TextAnchor.MiddleRight));
            return updated;
        }
    }
}
