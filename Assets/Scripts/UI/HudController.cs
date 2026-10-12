using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public sealed class HudController : MonoBehaviour
    {
        private int tacticalPage;
        internal const float MiniMapRange = 95f;
        internal const float EnemyHealthBarRange = 35f;
        internal const float ObjectivePanelHeight = 136f;
        internal const float StratagemPanelTop = 222f;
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
        private Vector2 loadoutScroll;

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
            hitMarker = 0.16f;
        }

        public void FlashDamage()
        {
            damageFlash = 1f;
        }

        public void ShowBanner(string text, float duration = 2.8f)
        {
            bannerText = text;
            bannerTimer = duration;
        }

        public void SetInteraction(string text, float progress)
        {
            interactionText = text;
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
                && game.State == GameState.Playing
                && Input.GetKeyDown(KeyCode.M))
            {
                tacticalMapOpen = !tacticalMapOpen;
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

            switch (game.State)
            {
                case GameState.MainMenu:
                    DrawMainMenu();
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
                    break;
                case GameState.Paused:
                    DrawGameplayHud();
                    DrawPauseMenu();
                    break;
                case GameState.Victory:
                case GameState.Defeat:
                    DrawGameplayHud();
                    DrawEndScreen();
                    break;
            }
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
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.025f, 0.034f, 0.032f, 0.72f));

            float width = Mathf.Min(Screen.width - 48f, 1120f);
            float left = (Screen.width - width) * 0.5f;
            float top = Mathf.Max(18f, Screen.height * 0.055f);

            GUI.Label(new Rect(left, top, width, 58f), "MINI HELLDIVERS", titleStyle);
            GUI.Label(
                new Rect(left, top + 52f, width, 34f),
                "第三人称战术射击原型  /  双派系高难度行动",
                subtitleStyle);

            float contentTop = top + 102f;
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

            float difficultyTop = contentTop + 158f;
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

                GUIStyle cardTitle = game.SelectedDifficulty == i ? selectedButtonStyle : buttonStyle;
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

            float controlsTop = difficultyTop + 174f;
            GUI.Label(
                new Rect(left, controlsTop, width - 310f, 70f),
                "选择地图与难度后，进入装备配置界面选择主武器、副武器和战术武器。",
                smallStyle);

            GUIStyle startStyle = startButtonStyle;
            GUI.backgroundColor = new Color(0.94f, 0.7f, 0.12f);
            if (GUI.Button(
                new Rect(left + width - 285f, controlsTop - 2f, 285f, 58f),
                "下一步：选择武器",
                startStyle))
            {
                game.OpenLoadoutMenu();
            }
            GUI.backgroundColor = Color.white;

            GUI.Label(
                new Rect(left, Screen.height - 50f, width, 28f),
                "本作为原创小型原型，不包含原作模型、贴图、音频或其他素材。",
                smallStyle);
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
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.018f, 0.026f, 0.024f, 0.94f));
            float width = Mathf.Min(Screen.width - 40f, 1480f);
            float left = (Screen.width - width) * 0.5f;
            float top = 24f;
            bool narrowHeader=width<680f;
            GUIStyle detailStyle=CachedStyle(7,subtitleStyle,fontSize:Screen.width<1000 ? 17 : 20,wordWrap:true);
            string detail=GameContent.GetFactionName(game.SelectedFaction)+"  ·  "
                +GameContent.GetDifficulty(game.SelectedDifficulty).Name+"  ·  投掷物全部携带";
            float detailWidth=narrowHeader ? width : width-326f;
            float detailHeight=Mathf.Max(48f,detailStyle.CalcHeight(new GUIContent(detail),detailWidth));
            float buttonTop=narrowHeader ? top+48f+detailHeight+6f : top+48f;
            float statsTop=narrowHeader ? buttonTop+52f : Mathf.Max(top+99f,top+44f+detailHeight+6f);
            string stats="卡牌显示：杀伤力、射速、穿甲、弹容量、后坐力；后坐力条越长，单发抖动越大。";
            float statsHeight=Mathf.Max(34f,smallStyle.CalcHeight(new GUIContent(stats),width));

            GUI.Label(
                new Rect(left, top, width, 46f),
                "配置武器",
                CachedStyle(6, titleStyle, fontSize: 34));
            GUI.Label(
                new Rect(left,top+44f,detailWidth,detailHeight),detail,detailStyle);

            GUI.Label(
                new Rect(left,statsTop,width,statsHeight),stats,
                smallStyle);

            if (GUI.Button(
                new Rect(narrowHeader ? left : left+width-310f,buttonTop,narrowHeader ? (width-12f)*.5f : 140f,44f),
                "返回",
                buttonStyle))
            {
                game.BackToMainMenu();
            }

            GUIStyle deployStyle = GUI.skin.button;
            GUI.backgroundColor = new Color(0.94f, 0.7f, 0.12f);
            if (GUI.Button(
                new Rect(narrowHeader ? left+(width+12f)*.5f : left+width-158f,buttonTop,narrowHeader ? (width-12f)*.5f : 158f,44f),
                "选择落地点",
                deployStyle))
            {
                game.OpenDeploymentMap();
            }
            GUI.backgroundColor = Color.white;

            float viewportTop=statsTop+statsHeight+9f;
            Rect viewport = new Rect(left,viewportTop,width,Mathf.Max(40f,Screen.height-viewportTop-16f));
            float contentWidth = viewport.width - 22f;
            int columns = GetLoadoutColumns(contentWidth);
            float rowHeight = 48f + Mathf.Ceil(4f / columns) * (WeaponCardHeight + 12f);
            float supportHeight=54f+Mathf.Ceil(SupportCatalog.Offensive.Length/(float)columns)*144f;
            float missionHeight=MissionSelectorHeight(contentWidth);
            float settingsHeight=contentWidth<300f ? 132f : 84f;
            float rowsTop=missionHeight+settingsHeight+8f;
            loadoutScroll = GUI.BeginScrollView(viewport, loadoutScroll, new Rect(0f, 0f, contentWidth, rowHeight * 3f+supportHeight+rowsTop));
            DrawMissionSelector(contentWidth);
            DrawStanceSetting(contentWidth,missionHeight,"C 蹲姿",true);
            DrawStanceSetting(contentWidth,missionHeight+settingsHeight*.5f,"X 匍匐",false);
            DrawWeaponSlotRow(
                0f,
                rowsTop,
                contentWidth,
                WeaponSlot.Primary,
                "主武器  [1]",
                WeaponCardHeight);
            DrawWeaponSlotRow(
                0f,
                rowsTop + rowHeight,
                contentWidth,
                WeaponSlot.Secondary,
                "副武器  [2]",
                WeaponCardHeight);
            DrawWeaponSlotRow(
                0f,
                rowsTop + rowHeight * 2f,
                contentWidth,
                WeaponSlot.Tactical,
                "战术武器  [3]",
                WeaponCardHeight);
            DrawSupportLoadout(rowsTop+rowHeight*3f,contentWidth,columns);
            GUI.EndScrollView();
        }

        private float MissionSelectorHeight(float width)
        {
            int columns=width<600f?1:3;
            return 34f+Mathf.Ceil(MissionOperation.TypeCount/(float)columns)*42f
                +Mathf.Max(40f,smallStyle.CalcHeight(new GUIContent(MissionOperation.Description(game.SelectedMissionType)),width))+12f;
        }
        private void DrawMissionSelector(float width)
        {
            GUI.Label(new Rect(0f,0f,width,28f),"行动类型",subtitleStyle);
            bool narrow=width<600f;float gap=8f,cardWidth=narrow ? width : (width-gap*2f)/3f;
            int columns=narrow?1:3;
            for(int i=0;i<MissionOperation.TypeCount;i++)
            {
                MissionType type=(MissionType)i;
                if(GUI.Button(new Rect((i%columns)*(cardWidth+gap),34f+(i/columns)*42f,cardWidth,38f),MissionOperation.Name(type),
                    game.SelectedMissionType==type ? selectedButtonStyle : buttonStyle))game.SelectedMissionType=type;
            }
            float descriptionTop=34f+Mathf.Ceil(MissionOperation.TypeCount/(float)columns)*42f;
            GUI.Label(new Rect(0f,descriptionTop,width,MissionSelectorHeight(width)-descriptionTop-12f),MissionOperation.Description(game.SelectedMissionType),smallStyle);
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

        private void DrawSupportLoadout(float top,float width,int columns)
        {
            GUI.Label(new Rect(0f,top,width,38f),"拆巢战备 · 选择最多 4 项（"+game.SelectedSupports.Count+" / 4）",subtitleStyle);
            float cardWidth=(width-12f*(columns-1))/columns;
            for(int i=0;i<SupportCatalog.Offensive.Length;i++)
            {
                StratagemType type=SupportCatalog.Offensive[i];bool selected=game.SelectedSupports.Contains(type);
                Rect card=new Rect(i%columns*(cardWidth+12f),top+44f+i/columns*144f,cardWidth,132f);
                DrawRect(card,selected ? new Color(.15f,.2f,.12f) : new Color(.04f,.06f,.05f));
                DrawBorder(card,selected ? new Color(.95f,.72f,.18f) : new Color(.25f,.3f,.25f),2f);
                if(GUI.Button(card,GUIContent.none,GUIStyle.none))
                {
                    if(selected && game.SelectedSupports.Count>1) game.SelectedSupports.Remove(type);
                    else if(!selected && game.SelectedSupports.Count<4) game.SelectedSupports.Add(type);
                }
                GUI.Label(new Rect(card.x+12f,card.y+9f,card.width-24f,27f),(selected ? "✓ " : "")+SupportCatalog.Name(type),bodyStyle);
                GUI.Label(new Rect(card.x+12f,card.y+43f,card.width-24f,42f),SupportCatalog.Description(type),smallStyle);
                GUI.Label(new Rect(card.x+12f,card.y+90f,card.width-24f,30f),"Ctrl + "+StratagemSystem.SequenceText(type)
                    +" · 冷却 "+SupportCatalog.Cooldown(type)+"s",smallStyle);
            }
        }

        private void DrawDeploymentMap()
        {
            DrawRect(
                new Rect(0f, 0f, Screen.width, Screen.height),
                new Color(0.012f, 0.02f, 0.019f, 0.98f));

            GUI.Label(
                new Rect(28f, 22f, Screen.width - 56f, 44f),
                "选择落地位置",
                CachedStyle(8, titleStyle, fontSize: 34));
            GUI.Label(
                new Rect(30f, 64f, Screen.width - 60f, 26f),
                GameContent.GetFactionName(game.SelectedFaction)
                    + "  ·  "
                    + GameContent.GetDifficulty(game.SelectedDifficulty).Name
                    + "  ·  点击地图上的干燥区域",
                subtitleStyle);

            Rect mapRect = GetMapRect();
            DrawTacticalMap(
                mapRect,
                true,
                game.SelectedFaction,
                game.SelectedDifficulty);

            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.MouseDown
                && currentEvent.button == 0
                && mapRect.Contains(currentEvent.mousePosition))
            {
                Vector2 worldPoint = MapScreenToWorld(
                    mapRect,
                    currentEvent.mousePosition);
                deploymentMapMessage = game.SetSelectedLandingPoint(worldPoint)
                    ? "落地点已确认"
                    : "该位置在水域、陡坡或目标区域内";
                currentEvent.Use();
            }

            float buttonWidth = 220f;
            float buttonY = mapRect.yMax + 18f;
            float buttonsWidth = buttonWidth * 3f + 24f;
            float buttonsLeft = (Screen.width - buttonsWidth) * 0.5f;
            if (GUI.Button(
                new Rect(buttonsLeft, buttonY, buttonWidth, 48f),
                "返回武器配置",
                buttonStyle))
            {
                game.BackToLoadoutMenu();
            }
            if (GUI.Button(
                new Rect(
                    buttonsLeft + buttonWidth + 12f,
                    buttonY,
                    buttonWidth,
                    48f),
                "随机安全点",
                buttonStyle))
            {
                game.SelectRandomLandingPoint();
                deploymentMapMessage = "已生成随机安全落地点";
            }
            GUI.enabled = game.HasSelectedLandingPoint;
            if (GUI.Button(
                new Rect(
                    buttonsLeft + (buttonWidth + 12f) * 2f,
                    buttonY,
                    buttonWidth,
                    48f),
                "确认部署",
                buttonStyle))
            {
                game.ConfirmDeployment();
            }
            GUI.enabled = true;

            string selectionText = game.HasSelectedLandingPoint
                ? "落点  X "
                    + Mathf.RoundToInt(game.SelectedLandingPoint.x)
                    + "  /  Z "
                    + Mathf.RoundToInt(game.SelectedLandingPoint.y)
                : "尚未选择落地点";
            GUI.Label(
                new Rect(
                    buttonsLeft,
                    buttonY + 54f,
                    buttonsWidth,
                    28f),
                selectionText,
                centerStyle);
            if (!string.IsNullOrEmpty(deploymentMapMessage))
            {
                GUI.Label(
                    new Rect(
                        buttonsLeft,
                        buttonY + 80f,
                        buttonsWidth,
                        28f),
                    deploymentMapMessage,
                    CachedStyle(9, centerStyle, color: new Color(0.95f, 0.7f, 0.16f)));
            }
        }

        private void DrawTacticalMapOverlay()
        {
            DrawRect(
                new Rect(0f, 0f, Screen.width, Screen.height),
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
                "战术地图  ·  按 M 关闭",
                centerStyle);
        }

        private Rect GetMapRect()
        {
            float size = Mathf.Min(
                Mathf.Min(Screen.width - 90f, Screen.height - 190f),
                920f);
            size = Mathf.Max(420f, size);
            return new Rect(
                (Screen.width - size) * 0.5f,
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

            if (deployment)
            {
                int objectiveCount = GameContent.GetDifficulty(difficultyLevel).ObjectiveCount;
                for (int i = 0; i < objectiveCount; i++)
                    DrawMapMarker(MapWorldToScreen(mapRect, MissionBuilder.GetObjectiveCoordinate(i)),
                        accent, 13f, faction==MissionFaction.Automatons ? "厂" : "巢");
                int operations=MissionOperation.TargetCount(game.SelectedMissionType,difficultyLevel);
                for(int i=0;i<operations;i++)DrawMapMarker(
                    MapWorldToScreen(mapRect,MissionOperation.PlannedCoordinate(game.SelectedMissionType,i)),
                    new Color(.1f,.85f,.95f),15f,MissionOperation.Marker(game.SelectedMissionType));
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

        private static Rect GetMiniMapRect()
        {
            float size = Mathf.Clamp(Mathf.Min(Screen.width, Screen.height) * 0.29f, 142f, 224f);
            return new Rect(Screen.width - size - 18f, 72f, size, size);
        }

        internal static bool ShowEnemyOnMap(EnemyController enemy)
        {
            return enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy;
        }

        internal static bool ShowObjectiveOnMap(NestObjective objective)
        {
            return objective != null && !objective.IsDestroyed && objective.gameObject.activeInHierarchy;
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
            return offset.sqrMagnitude <= MiniMapRange * MiniMapRange;
        }

        private Rect MiniMapWorldBounds()
        {
            Vector3 point = game.Player.transform.position;
            return new Rect(point.x - MiniMapRange, point.z - MiniMapRange, MiniMapRange * 2f, MiniMapRange * 2f);
        }

        private static Vector2 LocalMapWorldToScreen(Rect screen, Rect bounds, Vector3 point)
        {
            return new Vector2(screen.x + (point.x - bounds.x) / bounds.width * screen.width,
                screen.yMax - (point.z - bounds.y) / bounds.height * screen.height);
        }

        private void DrawLiveMapMarkers(Rect rect, float enemySize, float objectiveSize, bool local)
        {
            Rect bounds = local ? MiniMapWorldBounds() : new Rect();
            foreach (EnemyController enemy in EnemyController.Active)
                if (local ? ShowEnemyOnMiniMap(enemy, game.Player.transform.position) : ShowEnemyOnMap(enemy))
                    DrawMapDot(local ? LocalMapWorldToScreen(rect, bounds, enemy.Position)
                        : MapWorldToScreen(rect, new Vector2(enemy.Position.x, enemy.Position.z)),
                        new Color(1f, 0.12f, 0.1f), enemySize * EnemyMapMarkerScale(enemy.Kind));
            foreach (NestObjective objective in NestObjective.Active)
                if (ShowObjectiveOnMap(objective)
                    && (!local || bounds.Contains(new Vector2(objective.Position.x, objective.Position.z))))
                    DrawMapMarker(local ? LocalMapWorldToScreen(rect, bounds, objective.Position)
                        : MapWorldToScreen(rect, new Vector2(objective.Position.x, objective.Position.z)),
                        new Color(1f, 0.73f, 0.14f), objectiveSize,
                        objective.Faction == MissionFaction.Automatons ? "\u5382" : "\u5de2");
            foreach(MissionOperation objective in MissionOperation.Active)
                if(objective!=null && objective.gameObject.activeInHierarchy && !objective.IsComplete
                    && (!local || bounds.Contains(new Vector2(objective.MapPosition.x,objective.MapPosition.z))))
                    DrawMapMarker(local ? LocalMapWorldToScreen(rect,bounds,objective.MapPosition)
                        : MapWorldToScreen(rect,new Vector2(objective.MapPosition.x,objective.MapPosition.z)),
                        new Color(.1f,.85f,.95f),objectiveSize,MissionOperation.Marker(objective.Type));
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
            GUI.Label(new Rect(rect.xMax - 88f, rect.y + 2f, 82f, 20f), "95m  [M]", smallStyle);
            DrawRect(new Rect(rect.x, rect.yMax, rect.width, 30f), new Color(0.02f, 0.03f, 0.028f, 0.92f));
            GUI.Label(new Rect(rect.x + 6f, rect.yMax + 2f, rect.width - 12f, 26f),
                "<color=#35FFFF>▲ 自身</color>  <color=#FF3028>● 怪物</color>  <color=#FFBD24>□ 目标</color>",
                CachedStyle(10, smallStyle, fontSize: 11, richText: true));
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

        private void DrawWeaponSlotRow(
            float left,
            float top,
            float width,
            WeaponSlot slot,
            string label,
            float cardHeight)
        {
            GUIStyle rowLabel = CachedStyle(12, subtitleStyle, fontSize: 18);
            GUI.Label(new Rect(left, top, 180f, 24f), label, rowLabel);
            float gap = 12f;
            int columns = GetLoadoutColumns(width);
            float cardWidth = (width - gap * (columns - 1)) / columns;
            WeaponType[] choices = GameContent.GetWeaponChoices(slot);
            int first = 0;
            if (slot == WeaponSlot.Tactical)
            {
                int pages = Mathf.CeilToInt(choices.Length / 4f);
                tacticalPage = Mathf.Clamp(tacticalPage, 0, pages - 1);
                GUIStyle arrows = CachedStyle(13, buttonStyle, alignment: TextAnchor.MiddleCenter, padding: arrowButtonPadding, fontSize: 23);
                if (GUI.Button(new Rect(left + width - 158f, top, 40f, 34f), "‹", arrows))
                    tacticalPage = (tacticalPage + pages - 1) % pages;
                GUI.Label(new Rect(left + width - 112f, top, 66f, 34f),
                    (tacticalPage + 1) + " / " + pages, smallStyle);
                if (GUI.Button(new Rect(left + width - 40f, top, 40f, 34f), "›", arrows))
                    tacticalPage = (tacticalPage + 1) % pages;
                first = tacticalPage * 4;
                GUI.Label(new Rect(left + 185f, top, width - 350f, 34f),
                    "召唤 Ctrl + " + GameContent.GetTacticalSequenceDisplay(game.SelectedTactical), smallStyle);
            }
            for (int i = 0; i < Mathf.Min(4, choices.Length - first); i++)
            {
                DrawWeaponCard(
                    new Rect(
                        left + i % columns * (cardWidth + gap),
                        top + 44f + i / columns * (cardHeight + gap),
                        cardWidth,
                        cardHeight),
                    slot,
                    choices[first + i]);
            }
        }

        private void DrawWeaponCard(Rect rect, WeaponSlot slot, WeaponType type)
        {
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
                    + "\n穿甲能力：" + GameContent.GetArmorName(spec.Penetration),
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
            if (player == null)
            {
                return;
            }

            if (damageFlash > 0f)
            {
                DrawRect(
                    new Rect(0f, 0f, Screen.width, Screen.height),
                    new Color(0.65f, 0.02f, 0.01f, damageFlash * 0.22f));
            }

            if (drowningProgress > 0.001f)
            {
                DrawRect(
                    new Rect(0f, 0f, Screen.width, Screen.height),
                    new Color(0f, 0.015f, 0.025f, drowningProgress * 0.72f));
            }

            DrawRect(new Rect(0f, 0f, Screen.width, 58f), new Color(0.02f, 0.027f, 0.025f, 0.76f));
            if (bannerTimer <= 0f)
                GUI.Label(new Rect(18f, 8f, 380f, 42f),
                    game.CurrentDifficulty.Name + "  " + game.CurrentDifficulty.CodeName, subtitleStyle);
            DrawStratagemPanel(player);

            DrawMiniMap(player);
            float objectiveWidth = Mathf.Min(470f, Screen.width * 0.44f);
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
                new Rect(objectiveRect.x + 14f, objectiveRect.y + 34f, objectiveRect.width - 28f, 31f),
                game.ObjectiveText,
                CachedStyle(20, objectiveStyle, alignment: TextAnchor.UpperLeft, fontSize: 17));
            GUI.Label(
                new Rect(objectiveRect.x + 14f, objectiveRect.y + 72f, objectiveRect.width - 28f, 28f),
                "战区  " + GameContent.GetFactionName(game.SelectedFaction),
                smallStyle);
            GUI.Label(
                new Rect(objectiveRect.x + 14f, objectiveRect.y + 102f, objectiveRect.width - 28f, 28f),
                game.Mission != null ? game.Mission.PacingText : string.Empty,
                CachedStyle(36, smallStyle, fontSize: 13, color: new Color(.78f, .84f, .78f)));

            float bottomY = Screen.height - 98f;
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

            DrawRect(new Rect(Screen.width - 330f, bottomY, 312f, 78f), new Color(0.02f, 0.027f, 0.025f, 0.82f));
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
            GUI.Label(new Rect(Screen.width - 316f, bottomY + 8f, 284f, 34f), ammoText, ammoStyle);
            GUI.Label(
                new Rect(Screen.width - 316f, bottomY + 43f, 284f, 26f),
                grenadeEquipped
                    ? throwableName + "  [按 4 切换]"
                    : "[" + ((int)player.Weapon.CurrentSlot + 1) + "] "
                        + weapon.ShortName
                        + "  [" + GameContent.GetArmorName(weapon.Penetration) + "]"
                        + (player.Weapon.IsReloading ? "  [换弹中]" : string.Empty),
                CachedStyle(22, smallStyle, alignment: TextAnchor.MiddleRight));

            DrawBar(
                new Rect(18f, Screen.height - 15f, 310f, 6f),
                player.Stamina / player.MaxStamina,
                new Color(0.9f, 0.7f, 0.16f));

            DrawEnemyHealthBars(player.Camera);
            DrawCrosshair();

            if (hitMarker > 0f)
            {
                Color previous = GUI.color;
                GUI.color = new Color(1f, 0.88f, 0.35f, hitMarker / 0.16f);
                DrawRect(new Rect(Screen.width * 0.5f - 12f, Screen.height * 0.5f, 24f, 2f), Color.white);
                DrawRect(new Rect(Screen.width * 0.5f, Screen.height * 0.5f - 12f, 2f, 24f), Color.white);
                GUI.color = previous;
            }

            if (!string.IsNullOrEmpty(interactionText))
            {
                Rect promptRect = new Rect(Screen.width * 0.5f - 230f, Screen.height * 0.67f, 460f, 80f);
                DrawRect(promptRect, new Color(0.02f, 0.027f, 0.025f, 0.85f));
                GUI.Label(new Rect(promptRect.x + 12f, promptRect.y + 6f, promptRect.width - 24f, 30f), interactionText, centerStyle);
                DrawBar(
                    new Rect(promptRect.x + 38f, promptRect.y + 49f, promptRect.width - 76f, 12f),
                    interactionProgress,
                    new Color(0.95f, 0.67f, 0.14f));
            }

            if (extractionActive)
            {
                Rect extractionRect = new Rect(Screen.width * 0.5f - 220f, Screen.height * 0.76f, 440f, 58f);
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
                float bannerWidth = Mathf.Min(660f, Screen.width - 36f);
                float bannerY = 7f;
                DrawRect(
                    new Rect((Screen.width - bannerWidth) * .5f, bannerY, bannerWidth, 44f),
                    new Color(0.02f, 0.027f, 0.025f, 0.82f * alpha));
                GUI.Label(
                    new Rect((Screen.width - bannerWidth) * .5f + 10f, bannerY + 2f, bannerWidth - 20f, 40f),
                    bannerText,
                    CachedStyle(23, objectiveStyle, fontSize: 22));
            }

            if (!string.IsNullOrEmpty(hazardText))
            {
                Color previous = GUI.color;
                float pulse = 0.75f + Mathf.Sin(Time.unscaledTime * 7f) * 0.2f;
                GUI.color = new Color(1f, 1f, 1f, pulse);
                Rect hazardRect = new Rect(
                    Screen.width * 0.5f - 260f,
                    Screen.height * 0.60f,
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
                    Screen.width * 0.5f - 250f,
                    Screen.height * 0.82f,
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
            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;
            Color color = new Color(0.9f, 0.9f, 0.82f, 0.85f);
            float gap = 5f;
            if (game.Player != null && game.Player.Weapon != null && game.Player.Camera != null)
                gap += Mathf.Clamp(game.Player.Weapon.CurrentSpread * Screen.height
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
                Vector3 screenPosition = camera.WorldToScreenPoint(worldPosition);
                if (screenPosition.z <= 0f
                    || screenPosition.x < 8f
                    || screenPosition.x > Screen.width - 8f
                    || screenPosition.y < 8f
                    || screenPosition.y > Screen.height - 8f)
                {
                    continue;
                }

                float distance = Vector3.Distance(playerPosition, enemy.transform.position);
                float width = Mathf.Lerp(76f, 44f, Mathf.Clamp01(distance / EnemyHealthBarRange));
                float height = Mathf.Lerp(7f, 4f, Mathf.Clamp01(distance / EnemyHealthBarRange));
                Rect bar = new Rect(
                    screenPosition.x - width * 0.5f,
                    Screen.height - screenPosition.y - 18f,
                    width,
                    height);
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

            Rect panel = new Rect(18f, StratagemPanelTop, Mathf.Min(520f,Screen.width-36f), 94f);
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
                instruction = stratagemName + "已就绪 · 按住右键瞄准，左键投掷";
            }
            else if (stratagem.ExtractionBeaconAvailable)
            {
                instruction = "撤离指令  Ctrl + " + stratagem.ExtractionSequenceDisplay;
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
                CachedStyle(27, bodyStyle, fontSize: 17, fontStyle: FontStyle.Bold, color: new Color(0.9f, 0.94f, 0.9f)));
        }

        private void DrawMatchingStratagems(StratagemSystem stratagem)
        {
            int count = stratagem.MatchingStratagems.Count;
            float panelWidth = Mathf.Min(570f, Screen.width - 36f);
            float rowHeight = panelWidth < 430f ? 68f : 42f;
            float fullHeight = 60f + count * rowHeight;
            float visibleHeight = Mathf.Min(fullHeight, Mathf.Max(112f, Screen.height - StratagemPanelTop - 112f));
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
                GUI.Label(new Rect(6f, y + 1f, rowHeight > 42f ? rowsWidth - 12f : 175f, 36f),
                    StratagemSystem.GetDisplayName(type), smallStyle);
                Rect arrowsRect = rowHeight > 42f ? new Rect(6f, y + 28f, rowsWidth - 12f, 32f)
                    : new Rect(184f, y, rowsWidth - 190f, 32f);
                DrawStratagemArrowRow(arrowsRect,
                    stratagem.GetSequenceDisplay(type), stratagem.SequenceIndex);
            }
            GUI.EndScrollView();
            GUI.Label(new Rect(panel.x + 14f, panel.yMax - 22f, panel.width - 28f, 20f),
                "按住 Ctrl · W 上 / A 左 / S 下 / D 右", smallStyle);
        }

        private void DrawStratagemArrowRow(
            Rect rect,
            string sequence,
            int completedCount)
        {
            string[] arrows = sequence.Split(' ');
            const float gap = 7f;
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
            PlayerStanceSettings.CrouchHold=false;PlayerStanceSettings.ProneHold=false;
        }

        private void DrawPauseMenu()
        {
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(.015f, .02f, .018f, .78f));
            Rect panel = GetPausePanelRect(new Vector2(Screen.width, Screen.height));
            DrawRect(panel, new Color(.05f, .062f, .058f, .98f));
            DrawBorder(panel, new Color(.95f, .68f, .15f), 2f);
            Rect viewport = new Rect(panel.x + 10f, panel.y + 10f, panel.width - 20f, panel.height - 20f);
            float width = viewport.width - 20f;
            const string controls="WASD 移动  Shift 奔跑  Z 飞扑  G 肘击\nC 蹲姿  X 匍匐  飞扑后 Shift + W 起身\n鼠标左键射击 / 右键瞄准  R 换弹\n1 / 2 / 3 武器  4 切换投掷物";
            float controlsHeight=Mathf.Max(105f,bodyStyle.CalcHeight(new GUIContent(controls),width-32f));
            float settingsTop=68f+controlsHeight+2f;
            float stanceTop=settingsTop+187f;
            float stanceStep=width<300f ? 68f : 46f;
            float restoreTop=stanceTop+stanceStep*2f+6f;
            pauseScroll = GUI.BeginScrollView(viewport, pauseScroll, new Rect(0f, 0f, width, restoreTop+214f));
            GUI.Label(new Rect(16f, 14f, width - 32f, 42f), "行动暂停", CachedStyle(29, titleStyle, fontSize: 32));
            GUI.Label(new Rect(16f,68f,width-32f,controlsHeight),controls,bodyStyle);
            GUI.Label(new Rect(16f,settingsTop,width-32f,28f),"设置",subtitleStyle);
            game.NormalSensitivity = DrawPauseSlider(width, settingsTop+43f, "正常灵敏度", game.NormalSensitivity, false, 30);
            game.AimSensitivity = DrawPauseSlider(width, settingsTop+89f, "瞄准灵敏度", game.AimSensitivity, false, 31);
            float previousVolume = CombatAudio.MasterVolume;
            float nextVolume = DrawPauseSlider(width, settingsTop+135f, "战斗音量", previousVolume, true, 37);
            if (!Mathf.Approximately(previousVolume, nextVolume)) CombatAudio.MasterVolume = nextVolume;
            DrawStanceSetting(width,stanceTop,"C 蹲姿",true);
            DrawStanceSetting(width,stanceTop+stanceStep,"X 匍匐",false);
            if (GUI.Button(new Rect(Mathf.Max(16f, width - 138f), restoreTop, 120f, 34f), "恢复默认", buttonStyle))
                RestoreSettingsDefaults();
            if (GUI.Button(new Rect(18f, restoreTop+80f, width - 36f, 46f), "继续行动", buttonStyle)) game.ResumeGame();
            if (GUI.Button(new Rect(18f, restoreTop+142f, width - 36f, 42f), "返回任务菜单", buttonStyle)) game.ReturnToMenu();
            GUI.EndScrollView();
        }

        private float DrawPauseSlider(float width, float y, string label, float value, bool percent, int styleKey)
        {
            float labelWidth = Mathf.Min(170f, (width - 32f) * .34f);
            GUI.Label(new Rect(16f, y, labelWidth, 26f), label, bodyStyle);
            float updated = GUI.HorizontalSlider(new Rect(16f + labelWidth, y + 4f,
                Mathf.Max(30f, width - 32f - labelWidth - 76f), 20f), value, 0f, 1f);
            GUI.Label(new Rect(width - 88f, y - 2f, 72f, 28f),
                percent ? Mathf.RoundToInt(updated * 100f) + "%" : updated.ToString("F2"),
                CachedStyle(styleKey, bodyStyle, alignment: TextAnchor.MiddleRight));
            return updated;
        }

        private void DrawEndScreen()
        {
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.015f, 0.02f, 0.018f, 0.78f));
            float width = 620f;
            float left = (Screen.width - width) * 0.5f;
            float top = (Screen.height - 300f) * 0.5f;
            DrawRect(new Rect(left, top, width, 300f), new Color(0.05f, 0.062f, 0.058f, 0.98f));
            Color accent = game.State == GameState.Victory
                ? new Color(0.36f, 0.88f, 0.4f)
                : new Color(0.94f, 0.2f, 0.12f);
            DrawBorder(new Rect(left, top, width, 300f), accent, 2f);

            GUI.Label(
                new Rect(left + 30f, top + 30f, width - 60f, 58f),
                game.State == GameState.Victory ? "任务完成" : "潜兵阵亡",
                CachedStyle(32, titleStyle, fontSize: 38, alignment: TextAnchor.MiddleCenter, color: accent));

            string result = game.State == GameState.Victory
                ? "主要任务目标已完成，撤离信标确认回收。"
                : "潜兵阵亡，请重新部署。已完成的任务进度会保留。";
            GUI.Label(
                new Rect(left + 56f, top + 105f, width - 112f, 56f),
                result,
                CachedStyle(33, centerStyle, fontSize: 19));

            if (GUI.Button(new Rect(left + 48f, top + 198f, (width - 116f) * 0.5f, 50f), "再次部署", buttonStyle))
            {
                if (game.State == GameState.Defeat) game.RedeployPlayer();
                else game.StartMissionAsync(game.SelectedDifficulty, game.SelectedPrimary, game.SelectedSecondary,
                    game.SelectedTactical, game.SelectedFaction, game.SelectedLandingPoint);
            }

            if (GUI.Button(new Rect(left + 68f + (width - 116f) * 0.5f, top + 198f, (width - 116f) * 0.5f, 50f), "返回菜单", buttonStyle))
            {
                game.ReturnToMenu();
            }
        }

        private void DrawDeploymentLoading()
        {
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(.025f, .04f, .045f));
            float width = Mathf.Min(760f, Screen.width - 80f), left = (Screen.width - width) * .5f;
            float top = Screen.height * .36f;
            GUI.Label(new Rect(left, top - 38f, width, 28f), "操作提示", CachedStyle(34, centerStyle, color: new Color(.5f, .83f, .62f)));
            GUI.Label(new Rect(left, top, width, 134f), game.DeploymentTip,
                CachedStyle(35, centerStyle, fontSize: Screen.width < 1000 ? 22 : 27, wordWrap: true));
            DrawBar(new Rect(left, top + 162f, width, 14f), game.DeploymentProgress, new Color(.5f, .83f, .62f));
            GUI.Label(new Rect(left, top + 194f, width, 32f), Mathf.RoundToInt(game.DeploymentProgress * 100f) + "%", centerStyle);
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
