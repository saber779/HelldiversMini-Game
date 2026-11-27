using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class HudController : MonoBehaviour
    {
        internal const float MiniMapRange = 95f;
        internal const float EnemyHealthBarRange = 35f;
        internal const float ObjectivePanelHeight = 104f;
        internal const float StratagemPanelTop = 186f;
        private GameManager game;
        private Font font;
        private Texture2D whiteTexture;
        private Texture2D mapDotTexture;
        private Texture2D mapArrowTexture;
        private readonly Texture2D[] waterMapTextures = new Texture2D[2];
        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle bodyStyle;
        private GUIStyle smallStyle;
        private GUIStyle centerStyle;
        private GUIStyle buttonStyle;
        private GUIStyle selectedButtonStyle;
        private GUIStyle objectiveStyle;
        private GUIStyle startButtonStyle;
        private readonly Dictionary<int, GUIStyle> styleVariants = new Dictionary<int, GUIStyle>(48);
        private RectOffset weaponTitlePadding, arrowButtonPadding;
        private RectOffset stanceButtonPadding;
        private Vector2 pauseScroll, stratagemScroll;
        internal int CachedStyleCount { get { return styleVariants.Count; } }
        private float damageFlash;
        private float hitMarker;
        private float hitMarkerDuration;
        internal CombatHitFeedback HitFeedback { get; private set; }
        private float bannerTimer;
        private string bannerText;
        private string interactionText;
        private string hazardText;
        private float interactionProgress;
        private float extractionProgress;
        private bool extractionActive;
        private float drowningProgress;
        private bool drowningActive;
        private bool tacticalMapOpen;
        private string deploymentMapMessage;

        public void Initialize(GameManager manager)
        {
            game = manager;
            font = Font.CreateDynamicFontFromOSFont(
                new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "Arial" },
                18);
            whiteTexture = new Texture2D(1, 1);
            whiteTexture.SetPixel(0, 0, Color.white);
            whiteTexture.Apply();
            mapDotTexture = CreateMapIcon(false);
            mapArrowTexture = CreateMapIcon(true);
        }

        public void ShowHitMarker()
        {
            ShowHitMarker(CombatHitFeedback.Hit);
        }
        internal void ShowHitMarker(CombatHitFeedback feedback)
        {
            // A later pellet must not replace a kill/break in this short display window.
            if(hitMarker>0f && (int)feedback<(int)HitFeedback) return;
            HitFeedback=feedback;
            hitMarkerDuration=feedback==CombatHitFeedback.Kill ? .3f : feedback==CombatHitFeedback.ArmorBreak ? .24f : .16f;
            hitMarker=hitMarkerDuration;
        }

        public void FlashDamage()
        {
            damageFlash = 1f;
        }

        public void ShowBanner(string text, float duration = 2.8f)
        {
            bannerText = GameSettings.FormatHints(text);
            bannerTimer = duration;
        }

        public void SetInteraction(string text, float progress)
        {
            interactionText = GameSettings.FormatHints(text);
            interactionProgress = Mathf.Clamp01(progress);
        }

        public void SetExtractionProgress(bool active, float progress)
        {
            extractionActive = active;
            extractionProgress = Mathf.Clamp01(progress);
        }

        public void SetHazard(string text)
        {
            hazardText = text;
        }

        public void SetDrowningProgress(bool active, float progress)
        {
            drowningActive = active;
            drowningProgress = Mathf.Clamp01(progress);
        }

        private void Update()
        {
            damageFlash = Mathf.Max(0f, damageFlash - Time.unscaledDeltaTime * 1.7f);
            hitMarker = Mathf.Max(0f, hitMarker - Time.unscaledDeltaTime);
            bannerTimer = Mathf.Max(0f, bannerTimer - Time.unscaledDeltaTime);
            if (game != null && game.State != GameState.Playing)
            {
                tacticalMapOpen = false;
            }
            if (game != null
                && game.State == GameState.Playing && !game.LanPaused
                && GameSettings.Down(GameAction.Map))
            {
                tacticalMapOpen = !tacticalMapOpen;
                if(tacticalMapOpen)game.Mission?.Expedition?.CloseWorkbench();
            }
        }

        private void OnDestroy()
        {
            if (whiteTexture != null)
            {
                Destroy(whiteTexture);
            }
            if (mapDotTexture != null) Destroy(mapDotTexture);
            if (mapArrowTexture != null) Destroy(mapArrowTexture);
            foreach (Texture2D texture in terrainMapTextures) if (texture != null) Destroy(texture);
            foreach (Texture2D texture in waterMapTextures)
            {
                if (texture != null)
                {
                    Destroy(texture);
                }
            }
        }

        private void OnGUI()
        {
            if (game == null)
            {
                return;
            }

            EnsureStyles();
            GUI.skin.font = font;
            uiScale = ScaleFor(new Vector2(Screen.width, Screen.height), InterfaceScale);
            Matrix4x4 originalMatrix = GUI.matrix;
            GUI.matrix = originalMatrix * Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            try
            {
            if ((game.Lan.Reconnecting || game.Lan.Leaving) && game.State != GameState.Deploying)
            { DrawLanRecovery(); return; }
            switch (game.LanPaused ? GameState.Paused : game.State)
            {
                case GameState.MainMenu:
                    if (settingsOpen) DrawPauseNavigation(); else if (lanMenu || game.Lan.Client || game.Lan.Connecting) DrawLanRoom(); else DrawMainMenu();
                    break;
                case GameState.MissionSelection:
                    DrawMissionSelection();
                    break;
                case GameState.LoadoutMenu:
                    DrawLoadoutMenu();
                    break;
                case GameState.DeploymentMap:
                    DrawDeploymentMap();
                    break;
                case GameState.Deploying:
                    DrawDeploymentLoading();
                    break;
                case GameState.Playing:
                    DrawGameplayHud();
                    if (tacticalMapOpen)
                    {
                        DrawTacticalMapOverlay();
                    }
                    else DrawWorkbench();
                    break;
                case GameState.Paused:
                    DrawGameplayHud();
                    DrawPauseMenu();
                    break;
                case GameState.Victory:
                case GameState.Defeat:
                case GameState.Evacuated:
                    DrawGameplayHud();
                    DrawEndScreen();
                    break;
            }
            }
            finally { GUI.matrix = originalMatrix; }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null)
            {
                return;
            }
            weaponTitlePadding = new RectOffset(10, 10, 4, 4);
            arrowButtonPadding = new RectOffset(4, 4, 2, 2);
            stanceButtonPadding=new RectOffset(3,3,3,3);

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 46,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.96f, 0.93f, 0.78f) }
            };

            subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.95f, 0.69f, 0.16f) }
            };

            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
                normal = { textColor = new Color(0.86f, 0.88f, 0.84f) }
            };

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
                normal = { textColor = new Color(0.62f, 0.66f, 0.63f) }
            };

            centerStyle = new GUIStyle(bodyStyle)
            {
                alignment = TextAnchor.MiddleCenter
            };

            objectiveStyle = new GUIStyle(bodyStyle)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.92f, 0.91f, 0.78f) }
            };

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(18, 18, 10, 10),
                normal =
                {
                    background = whiteTexture,
                    textColor = new Color(0.78f, 0.8f, 0.76f)
                },
                hover =
                {
                    background = whiteTexture,
                    textColor = Color.white
                },
                active =
                {
                    background = whiteTexture,
                    textColor = new Color(1f, 0.78f, 0.2f)
                }
            };

            selectedButtonStyle = new GUIStyle(buttonStyle);
            selectedButtonStyle.normal.textColor = new Color(1f, 0.78f, 0.2f);
            selectedButtonStyle.hover.textColor = new Color(1f, 0.78f, 0.2f);
            startButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                normal = { background = whiteTexture, textColor = Color.black },
                hover = { background = whiteTexture, textColor = Color.black },
                active = { background = whiteTexture, textColor = Color.black }
            };
        }

        internal GUIStyle CachedStyle(int key, GUIStyle basis, int fontSize = -1,
            FontStyle? fontStyle = null, TextAnchor? alignment = null, Color? color = null,
            bool? wordWrap = null, TextClipping? clipping = null, RectOffset padding = null,
            bool? richText = null)
        {
            GUIStyle style;
            if (!styleVariants.TryGetValue(key, out style))
            {
                style = new GUIStyle(basis);
                styleVariants.Add(key, style);
            }
            if (fontSize >= 0) style.fontSize = fontSize;
            if (fontStyle.HasValue) style.fontStyle = fontStyle.Value;
            if (alignment.HasValue) style.alignment = alignment.Value;
            if (color.HasValue) style.normal.textColor = color.Value;
            if (wordWrap.HasValue) style.wordWrap = wordWrap.Value;
            if (clipping.HasValue) style.clipping = clipping.Value;
            if (padding != null) style.padding = padding;
            if (richText.HasValue) style.richText = richText.Value;
            return style;
        }

        private void DrawMainMenu()
        {
            DrawRect(new Rect(0f, 0f, UiWidth, UiHeight), new Color(0.025f, 0.034f, 0.032f, 0.72f));

            float width = Mathf.Min(UiWidth - 48f, 1120f);
            float left = (UiWidth - width) * 0.5f;
            float top = Mathf.Max(18f, UiHeight * 0.055f);

            GUI.Label(new Rect(left, top, width - 326f, 58f), "MINI HELLDIVERS", titleStyle);
            GUIStyle headerButton = CachedStyle(420,buttonStyle,fontSize:18,alignment:TextAnchor.MiddleCenter,padding:stanceButtonPadding);
            GUI.backgroundColor = new Color(.16f,.26f,.23f);
            if (GUI.Button(new Rect(left+width-310f,top+6f,182f,48f),
                game.Lan.Hosting ? "联机房间 · " + game.Lan.Count + "/4" : "局域网联机",headerButton)) OpenLanMenu();
            if (GUI.Button(new Rect(left+width-116f,top+6f,116f,48f),"设置",headerButton)) OpenSettings();
            GUI.backgroundColor = Color.white;
            GUI.Label(
                new Rect(left, top + 52f, width, 34f),
                "第三人称战术射击原型  /  双派系高难度行动",
                subtitleStyle);

            float contentTop = top + 118f;
            GUI.Label(new Rect(left,top+85f,width,20f),"资源仓库 · "+Archive.Materials.Summary,
                CachedStyle(349,smallStyle,fontSize:13));
            GUI.Label(
                new Rect(left, contentTop, 280f, 36f),
                "选择地图 / 战线",
                CachedStyle(1, subtitleStyle, fontSize: 21, alignment: TextAnchor.UpperLeft));

            float factionWidth = (width - 12f) * 0.5f;
            DrawFactionCard(
                new Rect(left, contentTop + 46f, factionWidth, 94f),
                MissionFaction.Terminids,
                "终结虫族",
                "虫巢、喷酸虫、猎手、冲锋虫与重型虫群");
            DrawFactionCard(
                new Rect(left + factionWidth + 12f, contentTop + 46f, factionWidth, 94f),
                MissionFaction.Automatons,
                "自动人机器人",
                "制造机、步兵、狂暴者、重装者和步行机甲");

            float difficultyTop = contentTop + 151f;
            GUI.Label(new Rect(left, difficultyTop, 220f, 28f), "选择难度 1 - 5", subtitleStyle);

            float cardGap = 8f;
            float cardWidth = (width - cardGap * 4f) / 5f;
            for (int i = 1; i <= 5; i++)
            {
                DifficultySpec spec = GameContent.GetDifficulty(i);
                Rect cardRect = new Rect(
                    left + (i - 1) * (cardWidth + cardGap),
                    difficultyTop + 32f,
                    cardWidth,
                    126f);
                DrawRect(cardRect, game.SelectedDifficulty == i
                    ? new Color(spec.Accent.r * 0.2f, spec.Accent.g * 0.2f, spec.Accent.b * 0.2f, 0.96f)
                    : new Color(0.055f, 0.068f, 0.064f, 0.95f));
                DrawBorder(cardRect, game.SelectedDifficulty == i ? spec.Accent : new Color(0.24f, 0.27f, 0.24f), 2f);

                GUIStyle cardTitle = CachedStyle(75,bodyStyle,fontStyle:FontStyle.Bold,color:game.SelectedDifficulty==i ? spec.Accent : new Color(.85f,.9f,.85f));
                if (GUI.Button(cardRect, GUIContent.none, GUIStyle.none))
                {
                    game.SelectedDifficulty = i;
                }
                GUI.Label(
                    new Rect(cardRect.x + 2f, cardRect.y + 2f, cardRect.width - 4f, 38f),
                    spec.Name,
                    cardTitle);

                GUIStyle codeStyle = CachedStyle(2, smallStyle, fontSize: 12, fontStyle: FontStyle.Bold, color: spec.Accent);
                GUI.Label(new Rect(cardRect.x + 14f, cardRect.y + 42f, cardRect.width - 28f, 22f), spec.CodeName, codeStyle);
                GUI.Label(
                    new Rect(cardRect.x + 10f, cardRect.y + 66f, cardRect.width - 20f, 54f),
                    spec.Description,
                    CachedStyle(3, smallStyle, fontSize: 13));
            }

            float controlsTop = difficultyTop + 170f;
            GUI.Label(
                new Rect(left, controlsTop, width - 310f, 70f),
                "行动流程：选择任务 → 选择落地点 → 配装 → 确认部署。",
                smallStyle);

            GUIStyle startStyle = startButtonStyle;
            GUI.backgroundColor = new Color(0.94f, 0.7f, 0.12f);
            if (GUI.Button(
                new Rect(left + width - 285f, controlsTop - 2f, 285f, 58f),
                "下一步：选择任务",
                startStyle))
            {
                game.OpenMissionSelection();
            }
            GUI.backgroundColor = Color.white;

            GUI.backgroundColor=new Color(.15f,.22f,.17f);
            if(GUI.Button(new Rect(left,controlsTop+35f,Mathf.Min(width-306f,510f),44f),
                "推荐试玩：边境清剿 · 虫族 · 约 10–15 分钟",buttonStyle))game.SelectFrontierPreset();
            GUI.backgroundColor=Color.white;
        }

        internal void OpenLanMenu() { lanMenu = true; }
        internal void ResetDeploymentMenu()
        {
            deploymentMapMessage = null; loadoutPage = 0;
        }

        private bool lanMenu, lanMoreAddressesOpen;
        private string lanHostAddress = string.Empty;
        private LanSession.HostAddress lanPrimaryAddress, lanVpnAddress;
        private readonly List<LanSession.HostAddress> lanOtherAddresses = new List<LanSession.HostAddress>();
        private Vector2 lanAddressScroll;
        private string lanCopiedAddress;
        private float lanCopyUntil;

        private void RefreshLanAddresses()
        {
            lanPrimaryAddress = lanVpnAddress = null;
            lanOtherAddresses.Clear();
            lanAddressScroll = Vector2.zero;
            foreach (var address in LanSession.Addresses())
            {
                if (address.IsVpn && lanVpnAddress == null) lanVpnAddress = address;
                else if (!address.IsVpn && lanPrimaryAddress == null) lanPrimaryAddress = address;
                else lanOtherAddresses.Add(address);
            }
        }

        private void DrawLanAddress(Rect row, LanSession.HostAddress address, string label)
        {
            DrawRect(row, new Color(.10f,.14f,.12f,.85f));
            GUI.Label(new Rect(row.x+8f,row.y+5f,150f,26f),address.Value,bodyStyle);
            GUI.Label(new Rect(row.x+164f,row.y+6f,row.width-270f,25f),label,smallStyle);
            bool copied = lanCopiedAddress == address.Value && Time.realtimeSinceStartup < lanCopyUntil;
            if (GUI.Button(new Rect(row.xMax-92f,row.y,92f,row.height),copied ? "已复制" : "复制 IP",buttonStyle))
            {
                GUIUtility.systemCopyBuffer = address.Value;
                lanCopiedAddress = address.Value;
                lanCopyUntil = Time.realtimeSinceStartup + 2f;
            }
        }
        private void DrawLanRoom()
        {
            DrawRect(new Rect(0f,0f,UiWidth,UiHeight),new Color(.025f,.034f,.032f,.92f));
            const float width = 680f, rowHeight = 36f;
            float left = (UiWidth-width)*.5f;
            var lan = game.Lan;
            int rows = (lanPrimaryAddress != null ? 1 : 0) + (lanVpnAddress != null ? 1 : 0);
            bool hasMore = lanOtherAddresses.Count > 0;
            float moreHeight = hasMore && lanMoreAddressesOpen ? rowHeight*Mathf.Min(2,lanOtherAddresses.Count) : 0f;
            float height = lan.Hosting ? 344f+rowHeight*Mathf.Max(1,rows)+(hasMore ? 34f : 0f)+moreHeight : 372f;
            float top = Mathf.Max(18f,Mathf.Min(UiHeight*.19f,UiHeight-height-18f));
            float exitY = top+334f;
            Color background = GUI.backgroundColor;
            GUI.backgroundColor = new Color(.20f,.28f,.24f);
            GUI.Label(new Rect(left,top,width,50f),"局域网行动",titleStyle);
            GUI.Label(new Rect(left,top+58f,width,30f),lan.Status.Length > 0 ? lan.Status : "1–4 人 · IPv4 / TCP " + LanSession.Port,smallStyle);
            if (lan.Hosting)
            {
                GUI.Label(new Rect(left,top+98f,width,30f),"小队：" + lan.Count + " / 4",subtitleStyle);
                GUI.Label(new Rect(left,top+140f,width-100f,26f),"房主 IP · 队友只需要填写一个地址",bodyStyle);
                if (GUI.Button(new Rect(left+width-92f,top+134f,92f,32f),"刷新",buttonStyle)) RefreshLanAddresses();
                float y = top+172f;
                if (lanPrimaryAddress != null)
                {
                    DrawLanAddress(new Rect(left,y,width,rowHeight-4f),lanPrimaryAddress,"同一路由器 · 推荐 · " + lanPrimaryAddress.Adapter);
                    y += rowHeight;
                }
                if (lanVpnAddress != null)
                {
                    DrawLanAddress(new Rect(left,y,width,rowHeight-4f),lanVpnAddress,
                        lanVpnAddress.IsRadmin ? "Radmin VPN · 需加入同一个虚拟网络" : "虚拟组网 · " + lanVpnAddress.Adapter);
                    y += rowHeight;
                }
                if (lanPrimaryAddress == null && lanVpnAddress == null)
                {
                    GUI.Label(new Rect(left,y,width,30f),"未找到可用的 IPv4 地址。请连接网络，然后点刷新。",smallStyle);
                    y += rowHeight;
                }
                if (hasMore)
                {
                    if (GUI.Button(new Rect(left,y,width,30f),lanMoreAddressesOpen ? "收起其他地址" : "其他地址（" + lanOtherAddresses.Count + "）",buttonStyle))
                        lanMoreAddressesOpen = !lanMoreAddressesOpen;
                    y += 34f;
                    if (moreHeight > 0f)
                    {
                        float contentWidth = lanOtherAddresses.Count > 2 ? width-20f : width;
                        lanAddressScroll = GUI.BeginScrollView(new Rect(left,y,width,moreHeight),lanAddressScroll,
                            new Rect(0f,0f,contentWidth,lanOtherAddresses.Count*rowHeight));
                        for (int i = 0; i < lanOtherAddresses.Count; i++)
                        {
                            var address = lanOtherAddresses[i];
                            DrawLanAddress(new Rect(0f,i*rowHeight,contentWidth,rowHeight-4f),address,
                                (address.IsVpn ? "虚拟组网 · " : "其他本地网卡 · ") + address.Adapter);
                        }
                        GUI.EndScrollView();
                        y += moreHeight;
                    }
                }
                GUI.Label(new Rect(left,y+8f,width,24f),"房主选择任务；每位队友独立选择落点、武器和火力支援。",smallStyle);
                y += 38f;
                if (GUI.Button(new Rect(left,y,width,38f),LateJoinLabel(),buttonStyle)) lan.AllowLateJoin = !lan.AllowLateJoin;
                bool previous = GUI.enabled; GUI.enabled = previous && (lan.Count >= 2 || lan.AllowLateJoin);
                if (GUI.Button(new Rect(left,y+46f,width,42f),"选择任务并部署",buttonStyle)) { lanMenu = false; game.OpenMissionSelection(); }
                GUI.enabled = previous;
                exitY = y+96f;
            }
            else if (lan.Suspended)
            {
                GUI.Label(new Rect(left,top+124f,width,42f),"角色与装备由房主保留，可在本局结束前接回。",bodyStyle);
                if (GUI.Button(new Rect(left,top+192f,width,48f),"返回上次对局",selectedButtonStyle)) lan.ResumeSavedRoom();
            }
            else if (lan.Client || lan.Connecting)
            {
                GUI.Label(new Rect(left,top+119f,width,40f),"小队：" + lan.Count + " / 4",subtitleStyle);
                if (lan.HasPlan)
                {
                    GUI.Label(new Rect(left,top+165f,width,32f),"队友配装确认：" + lan.PreparedCount + " / " + (lan.Count-1),bodyStyle);
                    if (GUI.Button(new Rect(left,top+208f,width,44f),lan.KitSubmitted ? "修改我的落点与配装" : "选择我的落点与配装",selectedButtonStyle))
                        lan.EditKit();
                }
            }
            else
            {
                if (GUI.Button(new Rect(left,top+105f,width,42f),"创建房间",buttonStyle))
                {
                    lan.Host();
                    if (lan.Hosting)
                    {
                        lanMoreAddressesOpen = false;
                        lanCopiedAddress = null;
                        RefreshLanAddresses();
                    }
                }
                GUI.Label(new Rect(left,top+164f,width,26f),"加入房间 · 只填房主的一个 IPv4，例如 192.168.1.10",bodyStyle);
                lanHostAddress = GUI.TextField(new Rect(left,top+198f,width-145f,38f),lanHostAddress,32);
                if (GUI.Button(new Rect(left+width-134f,top+198f,134f,38f),"加入",buttonStyle)) lan.Join(lanHostAddress);
                if (lan.HasSavedRoom && GUI.Button(new Rect(left,top+258f,width,38f),"返回上次对局",buttonStyle)) lan.ResumeSavedRoom();
            }
            if (GUI.Button(new Rect(left,exitY,width,38f),lan.Suspended ? "返回主菜单" : lan.Online || lan.Connecting ? "退出房间" : "返回主菜单",buttonStyle))
            {
                if (lan.Suspended) game.ReturnToMenu(); else lan.Stop();
                lanMenu = false;
            }
            GUI.backgroundColor = background;
        }

        private string LateJoinLabel() => "允许中途加入：" + (game.Lan.AllowLateJoin ? "开启" : "关闭");

        private void DrawLanRecovery()
        {
            DrawRect(new Rect(0f,0f,UiWidth,UiHeight),new Color(.025f,.034f,.032f,.94f));
            float width = Mathf.Min(UiWidth-36f,640f), left = (UiWidth-width)*.5f, top = UiHeight*.32f;
            var lan = game.Lan;
            Color background = GUI.backgroundColor;
            GUI.backgroundColor = new Color(.20f,.28f,.24f);
            GUI.Label(new Rect(left,top,width,54f),lan.Leaving ? "正在退出行动" : "正在返回行动",titleStyle);
            if (!lan.Leaving)
            {
                GUI.Label(new Rect(left,top+60f,width,35f),lan.MayRetry ? lan.Status + " · 剩余 " + lan.RetrySeconds + " 秒" : "已联系到房主，正在同步战场",bodyStyle);
                if (lan.MayRetry && GUI.Button(new Rect(left,top+110f,width,40f),"立即重试",buttonStyle)) lan.RetryNow();
                if (GUI.Button(new Rect(left,top+162f,width,40f),"返回联机大厅",buttonStyle)) lan.Suspend();
            }
            GUI.backgroundColor = background;
        }

        private void DrawFactionCard(
            Rect rect,
            MissionFaction faction,
            string title,
            string description)
        {
            bool selected = game.SelectedFaction == faction;
            Color accent = faction == MissionFaction.Automatons
                ? new Color(1f, 0.28f, 0.08f)
                : new Color(0.67f, 0.86f, 0.16f);
            DrawRect(rect, selected
                ? new Color(accent.r * 0.14f, accent.g * 0.14f, accent.b * 0.14f, 0.97f)
                : new Color(0.055f, 0.068f, 0.064f, 0.95f));
            DrawBorder(rect, selected ? accent : new Color(0.24f, 0.27f, 0.24f), 2f);

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                game.SelectedFaction = faction;
            }

            Rect titleRect = new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, 40f);
            DrawRect(
                titleRect,
                selected
                    ? new Color(accent.r * 0.34f, accent.g * 0.34f, accent.b * 0.34f, 0.98f)
                    : new Color(0.14f, 0.16f, 0.15f, 0.96f));
            DrawRect(
                new Rect(titleRect.x, titleRect.yMax - 2f, titleRect.width, 2f),
                accent);
            GUI.Label(
                titleRect,
                title,
                CachedStyle(4, GUI.skin.label, fontSize: 18, fontStyle: FontStyle.Bold, alignment: TextAnchor.MiddleCenter, color: selected ? new Color(1f, 0.88f, 0.42f) : new Color(0.87f, 0.91f, 0.86f)));
            GUI.Label(
                new Rect(rect.x + 14f, rect.y + 45f, rect.width - 28f, 42f),
                description,
                CachedStyle(5, smallStyle, fontSize: 14, wordWrap: true, alignment: TextAnchor.UpperLeft));
        }

        private void DrawLoadoutMenu()
        {
            DrawPagedLoadoutMenu();
        }

        private void DrawStanceSetting(float width,float y,string label,bool crouch)
        {
            bool hold=crouch ? PlayerStanceSettings.CrouchHold : PlayerStanceSettings.ProneHold;
            bool narrow=width<300f;
            GUI.Label(new Rect(16f,y,narrow ? width-32f : width*.42f,28f),label,bodyStyle);
            float x=narrow ? 16f : width*.48f,w=Mathf.Max(40f,(width-x-26f)*.5f),buttonY=y+(narrow ? 28f : 0f);
            GUIStyle regular=CachedStyle(38,buttonStyle,fontSize:16,padding:stanceButtonPadding);
            GUIStyle selected=CachedStyle(39,selectedButtonStyle,fontSize:16,padding:stanceButtonPadding);
            if(GUI.Button(new Rect(x,buttonY,w,32f),"切换",hold ? regular : selected))hold=false;
            if(GUI.Button(new Rect(x+w+6f,buttonY,w,32f),"按住",hold ? selected : regular))hold=true;
            if(crouch)PlayerStanceSettings.CrouchHold=hold;else PlayerStanceSettings.ProneHold=hold;
        }

        private void DrawDeploymentMap() { DrawDeploymentPresentation(); }

        private void DrawTacticalMapOverlay()
        {
            DrawRect(
                new Rect(0f, 0f, UiWidth, UiHeight),
                new Color(0.005f, 0.012f, 0.012f, 0.78f));
            Rect mapRect = GetMapRect();
            DrawTacticalMap(
                mapRect,
                false,
                game.SelectedFaction,
                game.SelectedDifficulty);
            GUI.Label(
                new Rect(
                    mapRect.x,
                    mapRect.yMax + 14f,
                    mapRect.width,
                    30f),
                "战术地图  ·  按 " + GameSettings.Hint(GameAction.Map) + " 关闭",
                centerStyle);
            DrawReconPanel(mapRect);
        }

        private Rect GetMapRect()
        {
            float size = Mathf.Min(
                Mathf.Min(UiWidth - 400f, UiHeight - 190f),
                920f);
            size = Mathf.Max(420f, size);
            return new Rect(
                (UiWidth - size - 302f) * 0.5f,
                105f,
                size,
                size);
        }

        private void DrawTacticalMap(
            Rect mapRect,
            bool deployment,
            MissionFaction faction,
            int difficultyLevel)
        {
            Color accent = faction == MissionFaction.Automatons
                ? new Color(1f, 0.28f, 0.08f)
                : new Color(0.65f, 0.86f, 0.16f);
            DrawRect(mapRect, new Color(0.035f, 0.05f, 0.045f, 0.98f));
            DrawMapTerrain(mapRect, faction);
            DrawBorder(mapRect, accent, 2f);

            for (int i = 1; i < 10; i++)
            {
                float t = i / 10f;
                DrawRect(
                    new Rect(
                        mapRect.x + mapRect.width * t,
                        mapRect.y,
                        1f,
                        mapRect.height),
                    new Color(0.24f, 0.3f, 0.27f, 0.22f));
                DrawRect(
                    new Rect(
                        mapRect.x,
                        mapRect.y + mapRect.height * t,
                        mapRect.width,
                        1f),
                    new Color(0.24f, 0.3f, 0.27f, 0.22f));
            }

            DrawMapWater(mapRect, faction);
            if(game.SelectedMissionType==MissionType.FrontierOperation)
            {
                FrontierOperation route=game.Mission!=null ? game.Mission.Frontier : null;
                Vector2 a=route!=null ? new Vector2(route.Intelligence.Position.x,route.Intelligence.Position.z) : FrontierOperation.PlannedStation(0);
                Vector2 b=MissionBuilder.GetObjectiveCoordinate(2),c=MissionBuilder.GetObjectiveCoordinate(0);
                Vector2 d=route!=null ? new Vector2(route.Uplink.Position.x,route.Uplink.Position.z) : FrontierOperation.PlannedStation(1);
                DrawRouteSegment(mapRect,a,b);DrawRouteSegment(mapRect,b,c);DrawRouteSegment(mapRect,c,d);
            }

            if (deployment)
            {
                int objectiveCount = GameContent.GetDifficulty(difficultyLevel).ObjectiveCount;
                for (int i = 0; i < objectiveCount; i++)
                    DrawMapMarker(MapWorldToScreen(mapRect, MissionBuilder.GetObjectiveCoordinate(i)),
                        accent, 13f,game.SelectedMissionType==MissionType.FrontierOperation && (i==0 || i==2)
                            ? "目" : faction==MissionFaction.Automatons ? "厂" : "巢");
                int operations=MissionOperation.TargetCount(game.SelectedMissionType,difficultyLevel);
                for(int i=0;i<operations;i++)DrawMapMarker(
                    MapWorldToScreen(mapRect,MissionOperation.PlannedCoordinate(game.SelectedMissionType,i)),
                    new Color(.1f,.85f,.95f),15f,game.SelectedMissionType==MissionType.FrontierOperation
                        ? i==0 ? "情" : i==1 ? "传" : "雷" : MissionOperation.Marker(game.SelectedMissionType));
            }
            else
            {
                DrawLiveMapMarkers(mapRect, 6f, 17f, false);
            }
            DrawMapMarker(
                MapWorldToScreen(mapRect, new Vector2(14f, -5f)),
                new Color(0.32f, 0.9f, 0.42f),
                15f,
                "E");
            if (game.HasSelectedLandingPoint)
            {
                DrawMapMarker(
                    MapWorldToScreen(
                        mapRect,
                        game.SelectedLandingPoint),
                    new Color(1f, 0.78f, 0.16f),
                    12f,
                    "L");
            }
            if (!deployment && game.Player != null)
            {
                Vector2 playerPoint = new Vector2(
                    game.Player.transform.position.x,
                    game.Player.transform.position.z);
                DrawPlayerMapMarker(MapWorldToScreen(mapRect, playerPoint), game.Player.transform.forward);
            }
        }

        private static Texture2D CreateMapIcon(bool arrow)
        {
            const int size = 32;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = arrow ? "Minimap Heading Arrow" : "Minimap Dot";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    bool inside = arrow ? v > -0.7f && v < 0.95f
                        && Mathf.Abs(u) < (0.95f - v) * 0.44f
                        && (v > -0.15f || Mathf.Abs(u) > (-0.15f - v) * 0.48f)
                        : u * u + v * v < 0.86f;
                    pixels[y * size + x] = inside ? Color.white : Color.clear;
                }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private Rect GetMiniMapRect()
        {
            float size = Mathf.Clamp(Mathf.Min(UiWidth, UiHeight) * 0.29f, 142f, 224f);
            return new Rect(UiWidth - size - 18f, 72f, size, size);
        }

        internal static bool ShowEnemyOnMap(EnemyController enemy)
        {
            return enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy;
        }

        internal static bool ShowObjectiveOnMap(NestObjective objective)
        {
            return objective != null && !objective.IsDestroyed && objective.gameObject.activeInHierarchy;
        }

        internal static bool ShowTacticalPodOnMap(TacticalWeaponPod pod)
        {
            return pod != null && pod.IsLanded && !pod.IsCollected && pod.gameObject.activeInHierarchy;
        }

        internal static float MapHeading(Vector3 forward)
        {
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        private void DrawMapDot(Vector2 point, Color color, float size)
        {
            Color savedColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(point.x - size * 0.5f, point.y - size * 0.5f, size, size), mapDotTexture);
            GUI.color = savedColor;
        }

        private void DrawPlayerMapMarker(Vector2 point, Vector3 forward)
        {
            DrawMapDot(point, new Color(0.04f, 0.95f, 1f), 7f);
            Matrix4x4 savedMatrix = GUI.matrix;
            Color savedColor = GUI.color;
            GUIUtility.RotateAroundPivot(MapHeading(forward), point);
            GUI.color = new Color(0.2f, 1f, 1f);
            GUI.DrawTexture(new Rect(point.x - 10f, point.y - 18f, 20f, 20f), mapArrowTexture);
            GUI.matrix = savedMatrix;
            GUI.color = savedColor;
        }

        internal static bool ShowEnemyOnMiniMap(EnemyController enemy, Vector3 playerPosition)
        {
            if (!ShowEnemyOnMap(enemy)) return false;
            Vector3 offset = enemy.Position - playerPosition;
            offset.y = 0f;
            float range=RadarRange(GameManager.Instance!=null?GameManager.Instance.Mission:null);
            return offset.sqrMagnitude <= range * range;
        }

        private Rect MiniMapWorldBounds()
        {
            Vector3 point = game.Player.transform.position;
            float range=RadarRange(game.Mission);
            return new Rect(point.x - range, point.z - range, range * 2f, range * 2f);
        }
        internal static float RadarRange(MissionManager mission)
        {return MiniMapRange+(mission!=null && mission.Frontier!=null && mission.Frontier.RadarOnline?30f:0f)
            +(mission!=null && mission.Events!=null?mission.Events.RadarBonus:0f)
            +(mission!=null && mission.Expedition!=null?mission.Expedition.RadarBonus:0f);}

        private static Vector2 LocalMapWorldToScreen(Rect screen, Rect bounds, Vector3 point)
        {
            return new Vector2(screen.x + (point.x - bounds.x) / bounds.width * screen.width,
                screen.yMax - (point.z - bounds.y) / bounds.height * screen.height);
        }

        private void DrawLiveMapMarkers(Rect rect, float enemySize, float objectiveSize, bool local)
        {
            Rect bounds = local ? MiniMapWorldBounds() : new Rect();
            if (game.Lan.InMission)
            {
                foreach (var teammate in game.Lan.Soldiers)
                {
                    if (teammate == null || teammate == game.Player || !teammate.IsAlive) continue;
                    Vector2 p = local ? LocalMapWorldToScreen(rect,bounds,teammate.transform.position)
                        : MapWorldToScreen(rect,new Vector2(teammate.transform.position.x,teammate.transform.position.z));
                    if (rect.Contains(p)) DrawMapDot(p,new Color(.4f,1f,.34f),7f);
                }
                foreach (var prop in game.Lan.WorldProps)
                {
                    if (prop.Kind > 3) continue;
                    Vector2 p = local ? LocalMapWorldToScreen(rect,bounds,prop.Target)
                        : MapWorldToScreen(rect,new Vector2(prop.Target.x,prop.Target.z));
                    if (rect.Contains(p)) DrawMapDot(p,prop.Kind == 2 ? new Color(.24f,.61f,1f) : new Color(1f,.75f,.22f),8f);
                }
            }

            DrawExpeditionMap(rect,local);
            var fieldEvent=game.Mission!=null && game.Mission.Events!=null?game.Mission.Events.Current:null;
            if(fieldEvent!=null && fieldEvent.gameObject.activeInHierarchy && !fieldEvent.IsComplete
                && (!local || bounds.Contains(new Vector2(fieldEvent.transform.position.x,fieldEvent.transform.position.z))))
                DrawMapMarker(local?LocalMapWorldToScreen(rect,bounds,fieldEvent.transform.position)
                    :MapWorldToScreen(rect,new Vector2(fieldEvent.transform.position.x,fieldEvent.transform.position.z)),new Color(.3f,.95f,.85f),objectiveSize,fieldEvent.Marker);
            foreach (EnemyController enemy in EnemyController.Active)
                if (local ? ShowEnemyOnMiniMap(enemy, game.Player.transform.position) : ShowEnemyOnMap(enemy))
                    DrawMapDot(local ? LocalMapWorldToScreen(rect, bounds, enemy.Position)
                        : MapWorldToScreen(rect, new Vector2(enemy.Position.x, enemy.Position.z)),
                        new Color(1f, 0.12f, 0.1f), enemySize * EnemyMapMarkerScale(enemy.Kind));
            foreach (TacticalWeaponPod pod in TacticalWeaponPod.Active)
                if (ShowTacticalPodOnMap(pod)
                    && (!local || bounds.Contains(new Vector2(pod.transform.position.x, pod.transform.position.z))))
                    DrawMapMarker(local ? LocalMapWorldToScreen(rect, bounds, pod.transform.position)
                        : MapWorldToScreen(rect, new Vector2(pod.transform.position.x, pod.transform.position.z)),
                        new Color(.25f, .65f, 1f), objectiveSize + 2f, "武");
            foreach (NestObjective objective in NestObjective.Active)
                if (ShowObjectiveOnMap(objective)
                    && (!local || bounds.Contains(new Vector2(objective.Position.x, objective.Position.z))))
                    DrawMapMarker(local ? LocalMapWorldToScreen(rect, bounds, objective.Position)
                        : MapWorldToScreen(rect, new Vector2(objective.Position.x, objective.Position.z)),
                        new Color(1f, 0.73f, 0.14f), objectiveSize,
                        game.Mission!=null && game.Mission.Frontier!=null && game.Mission.Frontier.IsPrimaryTarget(objective)
                            ? "目" : objective.Faction == MissionFaction.Automatons ? "\u5382" : "\u5de2");
            foreach(MissionOperation objective in MissionOperation.Active)
                if(objective!=null && objective.gameObject.activeInHierarchy && !objective.IsComplete
                    && (!local || bounds.Contains(new Vector2(objective.MapPosition.x,objective.MapPosition.z))))
                    DrawMapMarker(local ? LocalMapWorldToScreen(rect,bounds,objective.MapPosition)
                        : MapWorldToScreen(rect,new Vector2(objective.MapPosition.x,objective.MapPosition.z)),
                        objective.IsAvailable ? new Color(.1f,.85f,.95f) : new Color(.45f,.5f,.55f),objectiveSize,objective.MapMarker);
            foreach(MissionOperation objective in MissionOperation.Active)
                if(objective!=null && !objective.IsComplete && objective.Type==MissionType.DroneEscort
                    && (!local || bounds.Contains(new Vector2(objective.Destination.x,objective.Destination.z))))
                    DrawMapMarker(local?LocalMapWorldToScreen(rect,bounds,objective.Destination)
                        :MapWorldToScreen(rect,new Vector2(objective.Destination.x,objective.Destination.z)),
                        new Color(.25f,1f,.4f),objectiveSize,"收");
        }

        internal static float EnemyMapMarkerScale(EnemyKind kind)
        {
            if (kind == EnemyKind.Titan || kind == EnemyKind.Charger || kind == EnemyKind.Hulk
                || kind == EnemyKind.AnnihilatorTank) return 1.9f;
            return EnemySpawner.KindCost(kind) >= 5 || kind == EnemyKind.PheromoneCaller ? 1.45f : 1f;
        }

        private void DrawMiniMap(PlayerController player)
        {
            Rect rect = GetMiniMapRect();
            DrawRect(rect, new Color(0.025f, 0.055f, 0.047f, 0.92f));
            Rect bounds = MiniMapWorldBounds();
            DrawMapWater(rect, game.SelectedFaction, bounds);
            for (int i = 1; i < 4; i++)
            {
                DrawRect(new Rect(rect.x + rect.width * i / 4f, rect.y, 1f, rect.height),
                    new Color(0.35f, 0.55f, 0.47f, 0.16f));
                DrawRect(new Rect(rect.x, rect.y + rect.height * i / 4f, rect.width, 1f),
                    new Color(0.35f, 0.55f, 0.47f, 0.16f));
            }
            DrawLiveMapMarkers(rect, 5.5f, 15f, true);
            DrawPlayerMapMarker(rect.center, player.transform.forward);
            DrawBorder(rect, new Color(0.35f, 0.68f, 0.57f), 2f);
            GUI.Label(new Rect(rect.x + 4f, rect.y + 2f, 40f, 20f), "N \u2191", smallStyle);
            GUI.Label(new Rect(rect.xMax - 88f, rect.y + 2f, 82f, 20f), Mathf.RoundToInt(bounds.width*.5f)+"m  [" + GameSettings.Hint(GameAction.Map) + "]", smallStyle);
            DrawRect(new Rect(rect.x, rect.yMax, rect.width, 30f), new Color(0.02f, 0.03f, 0.028f, 0.92f));
            GUI.Label(new Rect(rect.x + 6f, rect.yMax + 2f, rect.width - 12f, 26f),
                (game.Lan.InMission ? "<color=#75FF58>● 队友</color> " : string.Empty)
                    + "<color=#35FFFF>▲ 自身</color> <color=#FF3028>● 敌人</color> <color=#FFBD24>□ 目标</color> <color=#408FFF>武</color>",
                CachedStyle(10, smallStyle, fontSize: 10, richText: true));
        }

        private static void DrawRouteSegment(Rect rect,Vector2 start,Vector2 end)
        {
            Vector2 a=MapWorldToScreen(rect,start),b=MapWorldToScreen(rect,end);
            Vector2 delta=b-a;float length=delta.magnitude;
            if(length<1f)return;
            Matrix4x4 saved=GUI.matrix;Color color=GUI.color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,a);
            GUI.color=new Color(.5f,.85f,.7f,.42f);
            for(float x=0;x<length;x+=12f)GUI.DrawTexture(new Rect(a.x+x,a.y-1f,Mathf.Min(6f,length-x),2f),Texture2D.whiteTexture);
            GUI.matrix=saved;GUI.color=color;
        }

        private static Vector2 MapWorldToScreen(
            Rect mapRect,
            Vector2 worldPoint)
        {
            float normalizedX = Mathf.InverseLerp(
                -MissionBuilder.MapHalfExtent,
                MissionBuilder.MapHalfExtent,
                worldPoint.x);
            float normalizedY = Mathf.InverseLerp(
                -MissionBuilder.MapHalfExtent,
                MissionBuilder.MapHalfExtent,
                worldPoint.y);
            return new Vector2(
                mapRect.x + normalizedX * mapRect.width,
                mapRect.yMax - normalizedY * mapRect.height);
        }

        private static Vector2 MapScreenToWorld(
            Rect mapRect,
            Vector2 screenPoint)
        {
            return new Vector2(
                Mathf.Lerp(
                    -MissionBuilder.MapHalfExtent,
                    MissionBuilder.MapHalfExtent,
                    Mathf.InverseLerp(
                        mapRect.x,
                        mapRect.xMax,
                        screenPoint.x)),
                Mathf.Lerp(
                    -MissionBuilder.MapHalfExtent,
                    MissionBuilder.MapHalfExtent,
                    Mathf.InverseLerp(
                        mapRect.yMax,
                        mapRect.y,
                        screenPoint.y)));
        }

        private void DrawMapWater(Rect mapRect, MissionFaction faction, Rect? worldBounds = null)
        {
            int factionIndex = (int)faction;
            Texture2D texture = waterMapTextures[factionIndex];
            if (texture == null)
            {
                const int resolution = 192;
                texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
                Color[] pixels = new Color[resolution * resolution];
                for (int row = 0; row < resolution; row++)
                {
                    for (int column = 0; column < resolution; column++)
                    {
                        Vector2 point = new Vector2(
                            Mathf.Lerp(-MissionBuilder.MapHalfExtent, MissionBuilder.MapHalfExtent,
                                column / (resolution - 1f)),
                            Mathf.Lerp(-MissionBuilder.MapHalfExtent, MissionBuilder.MapHalfExtent,
                                row / (resolution - 1f)));
                        float depth = MissionBuilder.GetPreviewWaterDepth(point, faction);
                        Color color = Color.Lerp(
                            new Color(0.24f, 0.52f, 0.47f, 0f),
                            new Color(0.08f, 0.29f, 0.38f, 1f),
                            1f - Mathf.Exp(-depth));
                        color.a = Mathf.SmoothStep(0f, 0.92f, Mathf.Clamp01(depth / 0.16f));
                        pixels[row * resolution + column] = color;
                    }
                }
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                waterMapTextures[factionIndex] = texture;
            }
            if (worldBounds.HasValue)
            {
                Rect bounds = worldBounds.Value;
                float extent = MissionBuilder.MapHalfExtent * 2f;
                Rect uv = new Rect((bounds.x + MissionBuilder.MapHalfExtent) / extent,
                    (bounds.y + MissionBuilder.MapHalfExtent) / extent, bounds.width / extent, bounds.height / extent);
                GUI.DrawTextureWithTexCoords(mapRect, texture, uv, true);
            }
            else GUI.DrawTexture(mapRect, texture, ScaleMode.StretchToFill, true);
        }

        private void DrawMapMarker(
            Vector2 center,
            Color color,
            float size,
            string label)
        {
            Rect marker = new Rect(
                center.x - size * 0.5f,
                center.y - size * 0.5f,
                size,
                size);
            DrawRect(marker, new Color(0.02f, 0.025f, 0.022f, 0.95f));
            DrawBorder(marker, color, 2f);
            GUI.Label(
                new Rect(
                    center.x - size,
                    center.y - size * 0.75f,
                    size * 2f,
                    size * 1.5f),
                label,
                CachedStyle(11, centerStyle, fontSize: 11, fontStyle: FontStyle.Bold, color: color));
        }

        private void DrawWeaponCard(Rect rect, WeaponSlot slot, WeaponType type)
        {
            if (rect.height < WeaponCardHeight)
            {
                DrawCompactWeaponCard(rect, slot, type); return;
            }
            WeaponSpec spec = GameContent.GetWeapon(type);
            bool selected = game.GetSelectedWeapon(slot) == type;
            bool hovered = rect.Contains(Event.current.mousePosition);
            Color background = selected
                ? new Color(spec.Accent.r * 0.14f, spec.Accent.g * 0.14f, spec.Accent.b * 0.14f, 0.98f)
                : hovered
                    ? new Color(0.095f, 0.115f, 0.105f, 0.98f)
                    : new Color(0.05f, 0.062f, 0.058f, 0.96f);
            DrawRect(rect, background);
            DrawBorder(
                rect,
                selected
                    ? spec.Accent
                    : hovered
                        ? new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, 0.78f)
                        : new Color(0.24f, 0.27f, 0.24f),
                selected || hovered ? 2.5f : 1.5f);

            Rect titleRect = new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, 58f);
            DrawRect(
                titleRect,
                selected
                    ? new Color(spec.Accent.r * 0.34f, spec.Accent.g * 0.34f, spec.Accent.b * 0.34f, 0.98f)
                    : new Color(0.14f, 0.16f, 0.15f, 0.96f));
            DrawRect(
                new Rect(titleRect.x, titleRect.yMax - 2f, titleRect.width, 2f),
                spec.Accent);

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                game.SetSelectedWeapon(slot, type);
            }
            GUI.Label(
                titleRect,
                spec.Name,
                CachedStyle(14, GUI.skin.label, fontSize: 18, wordWrap: true, padding: weaponTitlePadding, fontStyle: FontStyle.Bold, alignment: TextAnchor.MiddleCenter, clipping: TextClipping.Clip, color: selected ? new Color(1f, 0.88f, 0.42f) : hovered ? new Color(1f, 0.96f, 0.84f) : new Color(0.86f, 0.9f, 0.84f)));

            int burstDamage = Mathf.RoundToInt(spec.Damage * spec.PelletCount);
            int rate = Mathf.RoundToInt(60f / Mathf.Max(0.01f, spec.FireInterval));
            GUI.Label(
                new Rect(rect.x + 14f, rect.y + 68f, rect.width - 28f, 72f),
                "杀伤力：" + burstDamage
                    + "\n射速：" + rate + " RPM"
                    + "\n穿甲：" + GameContent.GetArmorName(spec.Penetration)+" · 有效 "+WeaponBallistics.EffectiveRange(type)+"m",
                CachedStyle(15, smallStyle, fontSize: 15, alignment: TextAnchor.UpperLeft));
            GUI.Label(new Rect(rect.x + 14f, rect.y + 142f, rect.width - 28f, 38f), spec.Description,
                CachedStyle(16, smallStyle, fontSize: 13, wordWrap: true, alignment: TextAnchor.UpperLeft));
            Rect capacityLabel = new Rect(rect.x + 14f, rect.y + 182f, rect.width - 28f, 20f);
            GUI.Label(capacityLabel, "弹容量：" + spec.MagazineSize + " / " + spec.ReserveAmmo,
                CachedStyle(17, smallStyle, fontSize: 13, alignment: TextAnchor.MiddleLeft));
            DrawBar(new Rect(rect.x + 14f, rect.y + 204f, rect.width - 28f, 7f),
                spec.MagazineSize / 150f, spec.Accent);
            Rect recoilLabel = new Rect(rect.x + 14f, rect.y + 214f, rect.width - 28f, 20f);
            GUI.Label(recoilLabel, GameContent.GetRecoilDisplay(type),
                CachedStyle(18, smallStyle, fontSize: 13, alignment: TextAnchor.MiddleLeft));
            float strength = GameContent.GetRecoilBarValue(type);
            DrawBar(new Rect(recoilLabel.x, rect.y + 236f, recoilLabel.width, 7f),
                strength, Color.Lerp(new Color(0.38f, 0.8f, 0.55f), new Color(1f, 0.48f, 0.18f), strength));
        }

        private void DrawGameplayHud()
        {
            PlayerController player = game.Player;
            if (player != null && game.Lan.InMission && !player.IsAlive)
                GUI.Label(new Rect(UiWidth*.25f,UiHeight*.54f,UiWidth*.5f,42f),"潜兵阵亡 · 等待小队增援…",subtitleStyle);
            if (player == null)
            {
                return;
            }

            if (damageFlash > 0f)
            {
                DrawRect(
                    new Rect(0f, 0f, UiWidth, UiHeight),
                    new Color(0.65f, 0.02f, 0.01f, damageFlash * 0.22f));
            }

            if (drowningProgress > 0.001f)
            {
                DrawRect(
                    new Rect(0f, 0f, UiWidth, UiHeight),
                    new Color(0f, 0.015f, 0.025f, drowningProgress * 0.72f));
            }

            DrawRect(new Rect(0f, 0f, UiWidth, 58f), new Color(0.02f, 0.027f, 0.025f, 0.76f));
            if (bannerTimer <= 0f)
                GUI.Label(new Rect(18f, 8f, 380f, 42f),
                    game.CurrentDifficulty.Name + "  " + game.CurrentDifficulty.CodeName, subtitleStyle);
            DrawStratagemPanel(player);

            DrawMiniMap(player);
            DrawExpeditionStatus();
            float objectiveWidth = Mathf.Min(350f, UiWidth * 0.40f);
            Rect objectiveRect = new Rect(
                18f,
                72f,
                objectiveWidth,
                ObjectivePanelHeight);
            DrawRect(objectiveRect, new Color(0.018f, 0.026f, 0.024f, 0.86f));
            DrawBorder(
                objectiveRect,
                game.SelectedFaction == MissionFaction.Automatons
                    ? new Color(1f, 0.3f, 0.06f)
                    : new Color(0.72f, 0.86f, 0.18f),
                2f);
            GUI.Label(
                new Rect(objectiveRect.x + 14f, objectiveRect.y + 8f, objectiveRect.width - 28f, 24f),
                "行动目标",
                CachedStyle(19, smallStyle, fontSize: 13, fontStyle: FontStyle.Bold, color: game.SelectedFaction == MissionFaction.Automatons ? new Color(1f, 0.38f, 0.12f) : new Color(0.74f, 0.88f, 0.2f)));
            GUI.Label(
                new Rect(objectiveRect.x + 14f, objectiveRect.y + 29f, objectiveRect.width - 28f, 36f),
                game.ObjectiveText,
                CachedStyle(20, objectiveStyle, alignment: TextAnchor.UpperLeft, fontSize: 15));
            GUI.Label(
                new Rect(objectiveRect.x + 14f, objectiveRect.y + 66f, objectiveRect.width - 28f, 18f),
                "战区  " + GameContent.GetFactionName(game.SelectedFaction),
                smallStyle);
            GUI.Label(
                new Rect(objectiveRect.x + 14f, objectiveRect.y + 83f, objectiveRect.width - 28f, 18f),
                game.Mission != null ? game.Mission.PacingText : string.Empty,
                CachedStyle(36, smallStyle, fontSize: 13, color: new Color(.78f, .84f, .78f)));

            float bottomY = UiHeight - 98f;
            DrawRect(new Rect(18f, bottomY, 310f, 78f), new Color(0.02f, 0.027f, 0.025f, 0.82f));
            GUI.Label(new Rect(34f, bottomY + 9f, 180f, 28f), "生命 " + Mathf.CeilToInt(player.Health), bodyStyle);
            GUI.Label(
                new Rect(34f, bottomY + 39f, 180f, 26f),
                "护甲 " + Mathf.CeilToInt(player.Armor),
                smallStyle);
            DrawBar(
                new Rect(160f, bottomY + 17f, 140f, 10f),
                player.Health / player.MaxHealth,
                new Color(0.3f, 0.86f, 0.38f));
            DrawBar(
                new Rect(160f, bottomY + 47f, 140f, 8f),
                player.Armor / player.MaxArmor,
                new Color(0.35f, 0.68f, 0.95f));

            DrawRect(new Rect(UiWidth - 330f, bottomY, 312f, 78f), new Color(0.02f, 0.027f, 0.025f, 0.82f));
            WeaponSpec weapon = player.Weapon.CurrentSpec;
            bool grenadeEquipped = player.Weapon.GrenadeEquipped;
            string throwableName = WeaponSystem.GetThrowableDisplayName(player.Weapon.SelectedThrowable);
            string ammoText = grenadeEquipped
                ? "x " + player.Weapon.GrenadeCount
                : player.Weapon.MagazineAmmo + " / " + player.Weapon.ReserveAmmo;
            Color weaponAccent = grenadeEquipped
                ? WeaponSystem.GetThrowableColor(player.Weapon.SelectedThrowable)
                : weapon.Accent;
            GUIStyle ammoStyle = CachedStyle(21, bodyStyle, fontSize: 24, fontStyle: FontStyle.Bold, alignment: TextAnchor.MiddleRight, color: weaponAccent);
            GUI.Label(new Rect(UiWidth - 316f, bottomY + 8f, 284f, 34f), ammoText, ammoStyle);
            GUI.Label(
                new Rect(UiWidth - 316f, bottomY + 43f, 284f, 26f),
                grenadeEquipped
                    ? throwableName + "  [" + GameSettings.Hint(GameAction.Grenade) + " 切换]"
                    : "[" + GameSettings.Hint(player.Weapon.CurrentSlot == WeaponSlot.Primary ? GameAction.Primary : player.Weapon.CurrentSlot == WeaponSlot.Secondary ? GameAction.Secondary : GameAction.Tactical) + "] "
                        + weapon.ShortName
                        + "  [" + GameContent.GetArmorName(weapon.Penetration) + "]"
                        + (player.Weapon.IsReloading ? "  [换弹中]" : string.Empty),
                CachedStyle(22, smallStyle, alignment: TextAnchor.MiddleRight));

            DrawBar(
                new Rect(18f, UiHeight - 15f, 310f, 6f),
                player.Stamina / player.MaxStamina,
                new Color(0.9f, 0.7f, 0.16f));

            DrawEnemyHealthBars(player.Camera);
            DrawCrosshair();
            if(player.Weapon.GuidedAimVisible)
                GUI.Label(new Rect(UiWidth*.5f-180f,UiHeight*.5f+30f,360f,26f),player.Weapon.HasGuidedLock ? "制导已锁定 · 可以开火" : "瞄准中甲或重甲目标以锁定",centerStyle);
            if(player.Weapon.ChargeProgress>0f)
            {
                GUI.Label(new Rect(UiWidth*.5f-90f,UiHeight*.5f+30f,180f,26f),"能量蓄积 "+Mathf.RoundToInt(player.Weapon.ChargeProgress*100f)+"%",centerStyle);
                DrawBar(new Rect(UiWidth*.5f-70f,UiHeight*.5f+58f,140f,5f),player.Weapon.ChargeProgress,weapon.Accent);
            }

            if (hitMarker > 0f)
            {
                Color previous = GUI.color;
                Color tint=HitFeedback==CombatHitFeedback.Kill ? new Color(1f,.3f,.19f)
                    : HitFeedback==CombatHitFeedback.ArmorBreak ? new Color(.3f,.87f,1f)
                    : HitFeedback==CombatHitFeedback.ArmorResisted ? new Color(.65f,.72f,.77f) : new Color(1f,.88f,.35f);
                tint.a=hitMarker/hitMarkerDuration; GUI.color=tint;
                Vector2 center=new Vector2(UiWidth*.5f,UiHeight*.5f);
                Matrix4x4 matrix=GUI.matrix;
                GUIUtility.RotateAroundPivot(HitFeedback==CombatHitFeedback.ArmorResisted ? 0f : 45f,center);
                float extent=HitFeedback==CombatHitFeedback.Kill ? 16f : 12f;
                DrawRect(new Rect(center.x-extent,center.y-1f,extent-6f,2f),Color.white);
                DrawRect(new Rect(center.x+6f,center.y-1f,extent-6f,2f),Color.white);
                DrawRect(new Rect(center.x-1f,center.y-extent,2f,extent-6f),Color.white);
                DrawRect(new Rect(center.x-1f,center.y+6f,2f,extent-6f),Color.white);
                GUI.matrix=matrix;
                GUI.color = previous;
            }

            if (!string.IsNullOrEmpty(interactionText))
            {
                Rect promptRect = new Rect(UiWidth * 0.5f - 230f, UiHeight * 0.67f, 460f, 80f);
                DrawRect(promptRect, new Color(0.02f, 0.027f, 0.025f, 0.85f));
                GUI.Label(new Rect(promptRect.x + 12f, promptRect.y + 6f, promptRect.width - 24f, 30f), interactionText, centerStyle);
                DrawBar(
                    new Rect(promptRect.x + 38f, promptRect.y + 49f, promptRect.width - 76f, 12f),
                    interactionProgress,
                    new Color(0.95f, 0.67f, 0.14f));
            }

            if (extractionActive)
            {
                Rect extractionRect = new Rect(UiWidth * 0.5f - 220f, UiHeight * 0.76f, 440f, 58f);
                DrawRect(extractionRect, new Color(0.02f, 0.027f, 0.025f, 0.82f));
                GUI.Label(new Rect(extractionRect.x, extractionRect.y + 3f, extractionRect.width, 25f), "撤离中，按住 E 并保持在信标范围内", centerStyle);
                DrawBar(
                    new Rect(extractionRect.x + 55f, extractionRect.y + 34f, extractionRect.width - 110f, 12f),
                    extractionProgress,
                    new Color(0.35f, 0.86f, 0.42f));
            }

            if (bannerTimer > 0f)
            {
                float alpha = Mathf.Clamp01(bannerTimer);
                float bannerWidth = Mathf.Min(660f, UiWidth - 36f);
                float bannerY = 7f;
                DrawRect(
                    new Rect((UiWidth - bannerWidth) * .5f, bannerY, bannerWidth, 44f),
                    new Color(0.02f, 0.027f, 0.025f, 0.82f * alpha));
                GUI.Label(
                    new Rect((UiWidth - bannerWidth) * .5f + 10f, bannerY + 2f, bannerWidth - 20f, 40f),
                    bannerText,
                    CachedStyle(23, objectiveStyle, fontSize: 22));
            }

            if (!string.IsNullOrEmpty(hazardText))
            {
                Color previous = GUI.color;
                float pulse = 0.75f + Mathf.Sin(Time.unscaledTime * 7f) * 0.2f;
                GUI.color = new Color(1f, 1f, 1f, pulse);
                Rect hazardRect = new Rect(
                    UiWidth * 0.5f - 260f,
                    UiHeight * 0.60f,
                    520f,
                    38f);
                DrawRect(hazardRect, new Color(0.42f, 0.015f, 0.01f, 0.78f));
                GUI.Label(
                    new Rect(hazardRect.x, hazardRect.y + 5f, hazardRect.width, 28f),
                    hazardText,
                    CachedStyle(24, centerStyle, fontSize: 18, fontStyle: FontStyle.Bold, color: new Color(1f, 0.82f, 0.72f)));
                GUI.color = previous;
            }

            if (drowningActive || drowningProgress > 0.01f)
            {
                Rect drowningRect = new Rect(
                    UiWidth * 0.5f - 250f,
                    UiHeight * 0.82f,
                    500f,
                    54f);
                DrawRect(drowningRect, new Color(0.01f, 0.025f, 0.04f, 0.9f));
                GUI.Label(
                    new Rect(drowningRect.x + 12f, drowningRect.y + 4f, drowningRect.width - 24f, 22f),
                    "淹死进度  " + Mathf.RoundToInt(drowningProgress * 100f) + "%",
                    centerStyle);
                DrawBar(
                    new Rect(drowningRect.x + 36f, drowningRect.y + 31f, drowningRect.width - 72f, 11f),
                    drowningProgress,
                    Color.Lerp(
                        new Color(0.18f, 0.7f, 1f),
                        new Color(0.8f, 0.02f, 0.02f),
                        drowningProgress));
            }
        }

        private void DrawCrosshair()
        {
            float centerX = UiWidth * 0.5f;
            float centerY = UiHeight * 0.5f;
            Color color = new Color(0.9f, 0.9f, 0.82f, 0.85f);
            float gap = 5f;
            if (game.Player != null && game.Player.Weapon != null && game.Player.Camera != null)
                gap += Mathf.Clamp(game.Player.Weapon.CurrentSpread * UiHeight
                    / (2f * Mathf.Tan(game.Player.Camera.fieldOfView * Mathf.Deg2Rad * 0.5f)), 0f, 32f);
            DrawRect(new Rect(centerX - gap - 7f, centerY - 1f, 7f, 2f), color);
            DrawRect(new Rect(centerX + gap, centerY - 1f, 7f, 2f), color);
            DrawRect(new Rect(centerX - 1f, centerY - gap - 7f, 2f, 7f), color);
            DrawRect(new Rect(centerX - 1f, centerY + gap, 2f, 7f), color);
            DrawRect(new Rect(centerX - 1f, centerY - 1f, 2f, 2f), color);
        }

        private void DrawEnemyHealthBars(Camera camera)
        {
            if (camera == null || tacticalMapOpen)
            {
                return;
            }

            Vector3 playerPosition = game.Player.transform.position;
            for (int i = 0; i < EnemyController.Active.Count; i++)
            {
                EnemyController enemy = EnemyController.Active[i];
                if (!ShowEnemyHealthBar(enemy, playerPosition, tacticalMapOpen))
                {
                    continue;
                }

                Vector3 worldPosition = enemy.transform.position
                    + Vector3.up * enemy.HeadWorldOffset;
                Vector3 screenPosition = ProjectToUi(camera, worldPosition);
                if (screenPosition.z <= 0f
                    || screenPosition.x < 8f
                    || screenPosition.x > UiWidth - 8f
                    || screenPosition.y < 8f
                    || screenPosition.y > UiHeight - 8f)
                {
                    continue;
                }

                float distance = Vector3.Distance(playerPosition, enemy.transform.position);
                float width = Mathf.Lerp(76f, 44f, Mathf.Clamp01(distance / EnemyHealthBarRange));
                float height = Mathf.Lerp(7f, 4f, Mathf.Clamp01(distance / EnemyHealthBarRange));
                Rect bar = new Rect(
                    screenPosition.x - width * 0.5f,
                    UiHeight - screenPosition.y - 18f,
                    width,
                    height);
                if(!enemy.IsInCombat && distance<24f && enemy.AwarenessState!=EnemyAwarenessState.Patrol)
                {
                    Color before=GUI.color;GUI.color=new Color(1f,.78f,.25f,.9f);
                    GUI.Label(new Rect(bar.center.x-10f,bar.y-27f,20f,24f),"?",centerStyle);
                    GUI.color=before;
                    if(enemy.AlertProgress>.08f)DrawBar(new Rect(bar.x,bar.y-4f,bar.width,2f),enemy.AlertProgress,new Color(1f,.78f,.25f));
                }
                DrawRect(
                    new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f),
                    new Color(0.01f, 0.014f, 0.012f, 0.88f));
                Color armorColor = enemy.ArmorTier == ArmorClass.Heavy
                    ? new Color(1f, 0.22f, 0.08f)
                    : enemy.ArmorTier == ArmorClass.Medium
                        ? new Color(1f, 0.7f, 0.12f)
                        : new Color(0.78f, 0.84f, 0.68f);
                DrawBorder(
                    new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f),
                    armorColor,
                    1f);
                Color healthColor = Color.Lerp(
                    new Color(0.9f, 0.12f, 0.06f),
                    new Color(0.3f, 0.9f, 0.28f),
                    enemy.HealthNormalized);
                DrawRect(
                    new Rect(
                        bar.x,
                        bar.y,
                        bar.width * enemy.HealthNormalized,
                        bar.height),
                    healthColor);

                if (enemy.IsStunned)
                {
                    DrawRect(
                        new Rect(bar.x, bar.yMax + 2f, bar.width, 2f),
                        new Color(0.18f, 0.68f, 1f));
                }

                if (distance < 28f)
                {
                    GUI.Label(
                        new Rect(bar.x + bar.width + 4f, bar.y - 5f, 34f, 16f),
                        GameContent.GetArmorName(enemy.ArmorTier),
                        CachedStyle(25, smallStyle, fontSize: 11, color: armorColor));
                }
            }
        }

        internal static bool ShowEnemyHealthBar(EnemyController enemy, Vector3 playerPosition, bool mapOpen)
        {
            return !mapOpen && ShowEnemyOnMap(enemy)
                && (enemy.Position - playerPosition).sqrMagnitude <= EnemyHealthBarRange * EnemyHealthBarRange;
        }

        private void DrawStratagemPanel(PlayerController player)
        {
            StratagemSystem stratagem = player.Stratagem;
            if (stratagem == null)
            {
                return;
            }

            bool visible = stratagem.IsEnteringSequence
                || stratagem.BeaconEquipped
                || stratagem.ExtractionBeaconAvailable
                || stratagem.ActiveCountdown > 0f
                || stratagem.CooldownRemaining > 0f;
            if (!visible)
            {
                return;
            }

            if (stratagem.IsEnteringSequence)
            {
                DrawMatchingStratagems(stratagem);
                return;
            }

            Rect panel = new Rect(18f, StratagemPanelTop, Mathf.Min(370f,UiWidth-36f), 78f);
            bool alert = stratagem.IsEnteringSequence
                || stratagem.BeaconEquipped
                || stratagem.ExtractionBeaconAvailable;
            Color accent = alert
                ? new Color(0.25f, 0.78f, 1f)
                : new Color(0.88f, 0.68f, 0.18f);
            DrawRect(panel, new Color(0.015f, 0.026f, 0.032f, 0.88f));
            DrawBorder(panel, accent, 2f);
            GUI.Label(
                new Rect(panel.x + 14f, panel.y + 7f, panel.width - 28f, 22f),
                stratagem.ExtractionBeaconAvailable
                    || stratagem.CurrentStratagem == StratagemType.ExtractionBeacon
                    ? "撤离信标指令"
                    : "战备指令",
                CachedStyle(26, smallStyle, fontSize: 13, fontStyle: FontStyle.Bold, color: accent));

            string instruction;
            string stratagemName=SupportCatalog.Name(stratagem.CurrentStratagem);
            if (stratagem.BeaconEquipped)
            {
                instruction = stratagemName + "已就绪 · " + GameSettings.Hint(GameAction.Aim) + "瞄准，" + GameSettings.Hint(GameAction.Fire) + "投掷";
            }
            else if (stratagem.ExtractionBeaconAvailable)
            {
                instruction = "撤离指令  " + GameSettings.Hint(GameAction.Stratagem) + " + " + stratagem.ExtractionSequenceDisplay;
            }
            else if (stratagem.ActiveCountdown > 0f)
            {
                instruction = stratagemName + "倒计时  "
                    + Mathf.CeilToInt(stratagem.ActiveCountdown) + " 秒";
            }
            else
            {
                instruction = "战备冷却  " + Mathf.CeilToInt(stratagem.CooldownRemaining) + " 秒";
            }

            GUI.Label(
                new Rect(panel.x + 14f, panel.y + 31f, panel.width - 28f, 38f),
                instruction,
                CachedStyle(27, bodyStyle, fontSize: 14, fontStyle: FontStyle.Bold, color: new Color(0.9f, 0.94f, 0.9f)));
        }

        private void DrawMatchingStratagems(StratagemSystem stratagem)
        {
            int count = stratagem.MatchingStratagems.Count;
            float panelWidth = Mathf.Min(370f, UiWidth - 36f);
            float rowHeight = 34f;
            float fullHeight = 60f + count * rowHeight;
            float visibleHeight = Mathf.Min(fullHeight, Mathf.Max(112f, UiHeight - StratagemPanelTop - 112f));
            Rect panel = new Rect(18f, StratagemPanelTop, panelWidth, visibleHeight);
            DrawRect(panel, new Color(0.015f, 0.026f, 0.032f, 0.92f));
            DrawBorder(panel, new Color(0.25f, 0.78f, 1f), 2f);
            GUI.Label(new Rect(panel.x + 14f, panel.y + 8f, panel.width - 28f, 22f),
                count > 1 ? "战备指令 · 继续输入以筛选" : "战备指令", smallStyle);
            Rect rowsViewport = new Rect(panel.x + 8f, panel.y + 34f, panel.width - 16f, panel.height - 60f);
            float rowsWidth = rowsViewport.width - (visibleHeight < fullHeight ? 20f : 0f);
            stratagemScroll = GUI.BeginScrollView(rowsViewport, stratagemScroll,
                new Rect(0f, 0f, rowsWidth, count * rowHeight));
            for (int row = 0; row < count; row++)
            {
                StratagemType type = stratagem.MatchingStratagems[row];
                float y = row * rowHeight;
                GUI.Label(new Rect(6f, y + 4f, 128f, 26f),
                    StratagemSystem.GetDisplayName(type), smallStyle);
                Rect arrowsRect = new Rect(140f, y, rowsWidth - 146f, 29f);
                DrawStratagemArrowRow(arrowsRect,
                    stratagem.GetSequenceDisplay(type), stratagem.SequenceIndex);
            }
            GUI.EndScrollView();
            GUI.Label(new Rect(panel.x + 14f, panel.yMax - 22f, panel.width - 28f, 20f),
                "按住 " + GameSettings.Hint(GameAction.Stratagem) + " · " + GameSettings.Hint(GameAction.Forward) + "↑ / " + GameSettings.Hint(GameAction.Left) + "← / " + GameSettings.Hint(GameAction.Backward) + "↓ / " + GameSettings.Hint(GameAction.Right) + "→", smallStyle);
        }

        private void DrawStratagemArrowRow(
            Rect rect,
            string sequence,
            int completedCount)
        {
            string[] arrows = sequence.Split(' ');
            const float gap = 4f;
            float tokenWidth = (rect.width - gap * (arrows.Length - 1)) / arrows.Length;
            for (int i = 0; i < arrows.Length; i++)
            {
                Rect token = new Rect(
                    rect.x + i * (tokenWidth + gap),
                    rect.y,
                    tokenWidth,
                    rect.height);
                bool completed = i < completedCount;
                bool current = i == completedCount;
                Color fill = completed
                    ? new Color(0.84f, 0.66f, 0.09f, 0.95f)
                    : new Color(0.08f, 0.095f, 0.1f, 0.96f);
                Color border = completed
                    ? new Color(1f, 0.82f, 0.2f)
                    : current
                        ? Color.white
                        : new Color(0.65f, 0.68f, 0.66f, 0.7f);
                DrawRect(token, fill);
                DrawBorder(token, border, current ? 2f : 1f);
                GUI.Label(
                    token,
                    arrows[i] == "W" ? "↑" : arrows[i] == "A" ? "←"
                        : arrows[i] == "S" ? "↓" : arrows[i] == "D" ? "→" : arrows[i],
                    CachedStyle(28, centerStyle, fontSize: 20, fontStyle: FontStyle.Bold, color: completed ? new Color(1f, 0.92f, 0.55f) : new Color(0.94f, 0.96f, 0.94f)));
            }
        }

        internal static Rect GetPausePanelRect(Vector2 screen)
        {
            float width = Mathf.Min(560f, Mathf.Max(160f, screen.x - 32f));
            float height = Mathf.Min(580f, Mathf.Max(120f, screen.y - 32f));
            return new Rect((screen.x - width) * .5f, (screen.y - height) * .5f, width, height);
        }

        internal void RestoreSettingsDefaults()
        {
            game.NormalSensitivity = .55f;
            game.AimSensitivity = .35f;
            CombatAudio.MasterVolume = .72f;
            CombatAudio.EffectsVolume=1f;CombatAudio.AmbienceVolume=1f;OperationMusic.MusicVolume=.6f;
            PlayerStanceSettings.CrouchHold=false;PlayerStanceSettings.ProneHold=false;
            GameSettings.ResetBindings(); GameSettings.Save();
        }

        private void DrawPauseMenu()
        {
            DrawPauseNavigation();
        }

        private void DrawEndScreen()
        {
            Color oldBackground=GUI.backgroundColor;GUI.backgroundColor=new Color(.15f,.22f,.18f);
            DrawRect(new Rect(0f, 0f, UiWidth, UiHeight), new Color(0.015f, 0.02f, 0.018f, 0.78f));
            float width = 620f;
            float left = (UiWidth - width) * 0.5f;
            float top = (UiHeight - 440f) * 0.5f;
            DrawRect(new Rect(left, top, width, 440f), new Color(0.05f, 0.062f, 0.058f, 0.98f));
            Color accent = game.State == GameState.Victory
                ? new Color(0.36f, 0.88f, 0.4f)
                : new Color(0.94f, 0.2f, 0.12f);
            if(game.State==GameState.Evacuated)accent=EquipmentGold;
            DrawBorder(new Rect(left, top, width, 440f), accent, 2f);

            GUI.Label(
                new Rect(left + 30f, top + 30f, width - 60f, 58f),
                game.State == GameState.Victory ? "任务完成" : game.State == GameState.Evacuated ? "提前撤离 · 主线未完成" : "潜兵阵亡",
                CachedStyle(32, titleStyle, fontSize: 30, alignment: TextAnchor.MiddleCenter, color: accent));

            string result = game.State == GameState.Victory
                ? "主要任务目标已完成，撤离信标确认回收。"
                : game.State == GameState.Evacuated ? "已安全撤离，带回60%携带材料；此次行动未完成。"
                : "已掉落一半携带物资，可按地图「遗」标记取回。任务、侦察与改装进度保留。";
            GUI.Label(
                new Rect(left + 56f, top + 105f, width - 112f, 56f),
                result,
                CachedStyle(33, centerStyle, fontSize: 19));

            var expedition=game.Mission!=null?game.Mission.Expedition:null;
            if(expedition!=null)
            {
                string resources=game.State==GameState.Defeat ? "仍携带："+expedition.Carried.Summary
                    : "带回仓库："+expedition.Banked.Summary+"\n未带回："+expedition.LeftBehind.Summary;
                GUI.Label(new Rect(left+40,top+182,width-80,90),resources,CachedStyle(350,bodyStyle,fontSize:16,wordWrap:true));
                if(game.State!=GameState.Defeat)GUI.Label(new Rect(left+40,top+286,width-80,48),"仓库累计："+Archive.Materials.Summary,
                    CachedStyle(351,smallStyle,fontSize:14,wordWrap:true));
            }
            if (game.Lan.InMission)
            {
                if (GUI.Button(new Rect(left+48f,top+358f,width-96f,50f),"返回联机菜单",buttonStyle))
                { lanMenu = true; game.ReturnToMenu(); }
                GUI.backgroundColor=oldBackground;
                return;
            }
            if (GUI.Button(new Rect(left + 48f, top + 358f, (width - 116f) * 0.5f, 50f), "再次部署", buttonStyle))
            {
                if (game.State == GameState.Defeat) game.RedeployPlayer();
                else game.StartMissionAsync(game.SelectedDifficulty, game.SelectedPrimary, game.SelectedSecondary,
                    game.SelectedTactical, game.SelectedFaction, game.SelectedLandingPoint);
            }

            if (GUI.Button(new Rect(left + 68f + (width - 116f) * 0.5f, top + 358f, (width - 116f) * 0.5f, 50f), "返回菜单", buttonStyle))
            {
                game.ReturnToMenu();
            }
            GUI.backgroundColor=oldBackground;
        }

        private void DrawDeploymentLoading()
        {
            DrawRect(new Rect(0f, 0f, UiWidth, UiHeight), new Color(.025f, .04f, .045f));
            float width = Mathf.Min(760f, UiWidth - 80f), left = (UiWidth - width) * .5f;
            float top = UiHeight * .36f;
            GUI.Label(new Rect(left, top - 38f, width, 28f), "操作提示", CachedStyle(34, centerStyle, color: new Color(.5f, .83f, .62f)));
            GUI.Label(new Rect(left, top, width, 134f), game.DeploymentTip,
                CachedStyle(35, centerStyle, fontSize: UiWidth < 1000 ? 22 : 27, wordWrap: true));
            if (game.Lan.Reconnecting && game.Lan.MayRetry)
                GUI.Label(new Rect(left,top+130f,width,28f),game.Lan.Status + " · 剩余 " + game.Lan.RetrySeconds + " 秒",centerStyle);
            if (game.Lan.Client && GUI.Button(new Rect(left + (width-246f)*.5f,top+232f,246f,38f),"返回菜单（可稍后重连）",buttonStyle))
                game.Lan.Suspend();
            DrawBar(new Rect(left, top + 162f, width, 14f), game.DeploymentProgress, new Color(.5f, .83f, .62f));
            if (game.Lan.Hosting && game.DeploymentProgress >= 1f)
                GUI.Label(new Rect(left,top+230f,width,32f),"队友配装确认：" + game.Lan.PreparedCount + " / " + (game.Lan.Count-1),centerStyle);
            GUI.Label(new Rect(left, top + 194f, width, 32f), Mathf.RoundToInt(game.DeploymentProgress * 100f) + "%"
                + (game.Lan.InMission && game.DeploymentProgress >= 1f ? " · 等待房主同步/小队就绪" : string.Empty), centerStyle);
        }

        internal const float WeaponCardHeight = 250f;
        internal static int GetLoadoutColumns(float width)
        { return Mathf.Clamp(Mathf.FloorToInt((width + 12f) / 312f), 1, 4); }

        private void DrawBar(Rect rect, float value, Color color)
        {
            DrawRect(rect, new Color(0.01f, 0.015f, 0.014f, 0.92f));
            DrawRect(
                new Rect(rect.x + 2f, rect.y + 2f, (rect.width - 4f) * Mathf.Clamp01(value), rect.height - 4f),
                color);
        }

        private void DrawRect(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = previous;
        }

        private void DrawBorder(Rect rect, Color color, float width)
        {
            DrawRect(new Rect(rect.x, rect.y, rect.width, width), color);
            DrawRect(new Rect(rect.x, rect.yMax - width, rect.width, width), color);
            DrawRect(new Rect(rect.x, rect.y, width, rect.height), color);
            DrawRect(new Rect(rect.xMax - width, rect.y, width, rect.height), color);
        }
    }
}
