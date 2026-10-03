using UnityEngine;

namespace MiniHelldivers
{
    public sealed class HudController : MonoBehaviour
    {
        private GameManager game;
        private Font font;
        private Texture2D whiteTexture;
        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle bodyStyle;
        private GUIStyle smallStyle;
        private GUIStyle centerStyle;
        private GUIStyle buttonStyle;
        private GUIStyle selectedButtonStyle;
        private GUIStyle objectiveStyle;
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

        public void Initialize(GameManager manager)
        {
            game = manager;
            font = Font.CreateDynamicFontFromOSFont(
                new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "Arial" },
                18);
            whiteTexture = new Texture2D(1, 1);
            whiteTexture.SetPixel(0, 0, Color.white);
            whiteTexture.Apply();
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
        }

        private void OnDestroy()
        {
            if (whiteTexture != null)
            {
                Destroy(whiteTexture);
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
                case GameState.Playing:
                    DrawGameplayHud();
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
                new GUIStyle(subtitleStyle)
                {
                    fontSize = 21,
                    alignment = TextAnchor.UpperLeft
                });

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

                GUIStyle codeStyle = new GUIStyle(smallStyle)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = spec.Accent }
                };
                GUI.Label(new Rect(cardRect.x + 14f, cardRect.y + 42f, cardRect.width - 28f, 22f), spec.CodeName, codeStyle);
                GUI.Label(
                    new Rect(cardRect.x + 10f, cardRect.y + 66f, cardRect.width - 20f, 54f),
                    spec.Description,
                    new GUIStyle(smallStyle) { fontSize = 13 });
            }

            float controlsTop = difficultyTop + 174f;
            GUI.Label(
                new Rect(left, controlsTop, width - 310f, 70f),
                "选择地图与难度后，进入装备配置界面选择主武器、副武器和战术武器。",
                smallStyle);

            GUIStyle startStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                normal = { background = whiteTexture, textColor = Color.black },
                hover = { background = whiteTexture, textColor = Color.black },
                active = { background = whiteTexture, textColor = Color.black }
            };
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
                new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    normal =
                    {
                        textColor = selected
                            ? new Color(1f, 0.88f, 0.42f)
                            : new Color(0.87f, 0.91f, 0.86f)
                    }
                });
            GUI.Label(
                new Rect(rect.x + 14f, rect.y + 45f, rect.width - 28f, 42f),
                description,
                new GUIStyle(smallStyle)
                {
                    fontSize = 14,
                    wordWrap = true,
                    alignment = TextAnchor.UpperLeft
                });
        }

        private void DrawLoadoutMenu()
        {
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.018f, 0.026f, 0.024f, 0.94f));
            float width = Mathf.Min(Screen.width - 24f, 1360f);
            float left = (Screen.width - width) * 0.5f;
            float top = 24f;

            GUI.Label(
                new Rect(left, top, width, 46f),
                "配置武器",
                new GUIStyle(titleStyle) { fontSize = 34 });
            GUI.Label(
                new Rect(left, top + 40f, width, 28f),
                GameContent.GetFactionName(game.SelectedFaction)
                    + "  ·  "
                    + GameContent.GetDifficulty(game.SelectedDifficulty).Name
                    + "  ·  投掷物全部携带",
                subtitleStyle);

            GUI.Label(
                new Rect(left, top + 64f, width - 340f, 26f),
                "卡牌显示：杀伤力、射速、穿甲能力、弹容量。",
                smallStyle);

            if (GUI.Button(
                new Rect(left + width - 310f, top + 48f, 140f, 44f),
                "返回",
                buttonStyle))
            {
                game.BackToMainMenu();
            }

            GUIStyle deployStyle = GUI.skin.button;
            GUI.backgroundColor = new Color(0.94f, 0.7f, 0.12f);
            if (GUI.Button(
                new Rect(left + width - 158f, top + 48f, 158f, 44f),
                "部署",
                deployStyle))
            {
                game.StartMission(
                    game.SelectedDifficulty,
                    game.SelectedPrimary,
                    game.SelectedSecondary,
                    game.SelectedTactical,
                    game.SelectedFaction);
            }
            GUI.backgroundColor = Color.white;

            float rowsTop = top + 102f;
            DrawWeaponSlotRow(
                left,
                rowsTop,
                width,
                WeaponSlot.Primary,
                "主武器  [1]",
                152f);
            DrawWeaponSlotRow(
                left,
                rowsTop + 178f,
                width,
                WeaponSlot.Secondary,
                "副武器  [2]",
                152f);
            DrawWeaponSlotRow(
                left,
                rowsTop + 356f,
                width,
                WeaponSlot.Tactical,
                "战术武器  [3]",
                152f);
        }

        private void DrawWeaponSlotRow(
            float left,
            float top,
            float width,
            WeaponSlot slot,
            string label,
            float cardHeight)
        {
            GUIStyle rowLabel = new GUIStyle(subtitleStyle)
            {
                fontSize = 18
            };
            GUI.Label(new Rect(left, top, 180f, 24f), label, rowLabel);
            float gap = 8f;
            float cardWidth = (width - gap * 3f) / 4f;
            WeaponType[] choices = GameContent.GetWeaponChoices(slot);
            for (int i = 0; i < choices.Length; i++)
            {
                DrawWeaponCard(
                    new Rect(
                        left + i * (cardWidth + gap),
                        top + 27f,
                        cardWidth,
                        cardHeight),
                    slot,
                    choices[i]);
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

            Rect titleRect = new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, 46f);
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
                new GUIStyle(GUI.skin.label)
                {
                    fontSize = 19,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    clipping = TextClipping.Clip,
                    normal =
                    {
                        textColor = selected
                            ? new Color(1f, 0.88f, 0.42f)
                            : hovered
                                ? new Color(1f, 0.96f, 0.84f)
                                : new Color(0.86f, 0.9f, 0.84f)
                    }
                });

            int burstDamage = Mathf.RoundToInt(spec.Damage * spec.PelletCount);
            int rate = Mathf.RoundToInt(60f / Mathf.Max(0.01f, spec.FireInterval));
            GUI.Label(
                new Rect(rect.x + 10f, rect.y + 54f, rect.width - 20f, rect.height - 58f),
                "杀伤力：" + burstDamage
                    + "\n射速：" + rate + " RPM"
                    + "\n穿甲能力：" + GameContent.GetArmorName(spec.Penetration)
                    + "\n弹容量：" + spec.MagazineSize + " / " + spec.ReserveAmmo,
                new GUIStyle(smallStyle)
                {
                    fontSize = 15,
                    alignment = TextAnchor.UpperLeft
                });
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
            GUI.Label(
                new Rect(18f, 8f, 380f, 42f),
                game.CurrentDifficulty.Name + "  " + game.CurrentDifficulty.CodeName,
                subtitleStyle);
            DrawStratagemPanel(player);

            float objectiveWidth = Mathf.Min(470f, Screen.width * 0.34f);
            Rect objectiveRect = new Rect(
                Screen.width - objectiveWidth - 18f,
                72f,
                objectiveWidth,
                112f);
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
                new GUIStyle(smallStyle)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    normal =
                    {
                        textColor = game.SelectedFaction == MissionFaction.Automatons
                            ? new Color(1f, 0.38f, 0.12f)
                            : new Color(0.74f, 0.88f, 0.2f)
                    }
                });
            GUI.Label(
                new Rect(objectiveRect.x + 14f, objectiveRect.y + 34f, objectiveRect.width - 28f, 31f),
                game.ObjectiveText,
                new GUIStyle(objectiveStyle)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = 17
                });
            GUI.Label(
                new Rect(objectiveRect.x + 14f, objectiveRect.y + 72f, objectiveRect.width - 28f, 28f),
                "战区  " + GameContent.GetFactionName(game.SelectedFaction),
                smallStyle);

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
            string throwableName = player.Weapon.SelectedThrowable == ThrowableType.Stun
                ? "G-23 STUN"
                : "G-16 IMPACT";
            string ammoText = grenadeEquipped
                ? "x " + player.Weapon.GrenadeCount
                : player.Weapon.MagazineAmmo + " / " + player.Weapon.ReserveAmmo;
            Color weaponAccent = grenadeEquipped
                ? new Color(1f, 0.38f, 0.08f)
                : weapon.Accent;
            GUIStyle ammoStyle = new GUIStyle(bodyStyle)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = weaponAccent }
            };
            GUI.Label(new Rect(Screen.width - 316f, bottomY + 8f, 284f, 34f), ammoText, ammoStyle);
            GUI.Label(
                new Rect(Screen.width - 316f, bottomY + 43f, 284f, 26f),
                grenadeEquipped
                    ? throwableName + "  [按 4 切换]"
                    : "[" + ((int)player.Weapon.CurrentSlot + 1) + "] "
                        + weapon.Name
                        + "  [" + GameContent.GetArmorName(weapon.Penetration) + "]"
                        + (player.Weapon.IsReloading ? "  [换弹中]" : string.Empty),
                new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleRight });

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
                DrawRect(
                    new Rect(Screen.width * 0.5f - 330f, 202f, 660f, 62f),
                    new Color(0.02f, 0.027f, 0.025f, 0.82f * alpha));
                GUI.Label(
                    new Rect(Screen.width * 0.5f - 320f, 209f, 640f, 48f),
                    bannerText,
                    new GUIStyle(objectiveStyle) { fontSize = 22 });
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
                    new GUIStyle(centerStyle)
                    {
                        fontSize = 18,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = new Color(1f, 0.82f, 0.72f) }
                    });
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
            DrawRect(new Rect(centerX - 12f, centerY - 1f, 7f, 2f), color);
            DrawRect(new Rect(centerX + 5f, centerY - 1f, 7f, 2f), color);
            DrawRect(new Rect(centerX - 1f, centerY - 12f, 2f, 7f), color);
            DrawRect(new Rect(centerX - 1f, centerY + 5f, 2f, 7f), color);
        }

        private void DrawEnemyHealthBars(Camera camera)
        {
            if (camera == null)
            {
                return;
            }

            for (int i = 0; i < EnemyController.Active.Count; i++)
            {
                EnemyController enemy = EnemyController.Active[i];
                if (enemy == null || enemy.IsDead)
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

                float distance = Vector3.Distance(camera.transform.position, enemy.transform.position);
                float width = Mathf.Lerp(76f, 36f, Mathf.Clamp01(distance / 90f));
                float height = Mathf.Lerp(7f, 4f, Mathf.Clamp01(distance / 90f));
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
                        new GUIStyle(smallStyle)
                        {
                            fontSize = 11,
                            normal = { textColor = armorColor }
                        });
                }
            }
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

            Rect panel = new Rect(18f, 72f, 520f, 82f);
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
                new GUIStyle(smallStyle)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = accent }
                });

            string instruction;
            string stratagemName;
            switch (stratagem.CurrentStratagem)
            {
                case StratagemType.SupplyPod:
                    stratagemName = "补给仓";
                    break;
                case StratagemType.TacticalWeapon:
                    stratagemName = "战术武器仓";
                    break;
                case StratagemType.ExtractionBeacon:
                    stratagemName = "撤离信标";
                    break;
                default:
                    stratagemName = "飞鹰空袭";
                    break;
            }
            if (stratagem.IsEnteringSequence)
            {
                instruction = string.Empty;
            }
            else if (stratagem.BeaconEquipped)
            {
                instruction = stratagemName + "信标已就绪 · 左键投掷";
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

            if (stratagem.IsEnteringSequence)
            {
                GUI.Label(
                    new Rect(panel.x + 14f, panel.y + 30f, 150f, 22f),
                    stratagem.SequenceIndex == 0 ? "按住 Ctrl" : stratagemName,
                    new GUIStyle(smallStyle)
                    {
                        fontSize = 13,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = new Color(0.88f, 0.92f, 0.9f) }
                    });
                if (stratagem.SequenceIndex == 0)
                {
                    if (stratagem.ExtractionBeaconAvailable)
                    {
                        DrawStratagemArrowRow(
                            new Rect(panel.x + 142f, panel.y + 36f, 350f, 29f),
                            stratagem.ExtractionSequenceDisplay,
                            0);
                    }
                    else
                    {
                        GUI.Label(
                            new Rect(panel.x + 142f, panel.y + 34f, panel.width - 156f, 28f),
                            "↑ 飞鹰空袭   ↓ 补给仓   ← 战术武器",
                            new GUIStyle(bodyStyle)
                            {
                                fontSize = 14,
                                fontStyle = FontStyle.Bold,
                                normal = { textColor = new Color(0.9f, 0.94f, 0.9f) }
                            });
                    }
                }
                else
                {
                    DrawStratagemArrowRow(
                        new Rect(panel.x + 142f, panel.y + 36f, 350f, 29f),
                        stratagem.CurrentSequenceDisplay,
                        stratagem.SequenceIndex);
                }
            }
            else
            {
                GUI.Label(
                    new Rect(panel.x + 14f, panel.y + 31f, panel.width - 28f, 38f),
                    instruction,
                    new GUIStyle(bodyStyle)
                    {
                        fontSize = 17,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = new Color(0.9f, 0.94f, 0.9f) }
                    });
            }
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
                    arrows[i],
                    new GUIStyle(centerStyle)
                    {
                        fontSize = 20,
                        fontStyle = FontStyle.Bold,
                        normal =
                        {
                            textColor = completed
                                ? new Color(1f, 0.92f, 0.55f)
                                : new Color(0.94f, 0.96f, 0.94f)
                        }
                    });
            }
        }

        private void DrawPauseMenu()
        {
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.015f, 0.02f, 0.018f, 0.78f));
            float width = 560f;
            float height = 510f;
            float left = (Screen.width - width) * 0.5f;
            float top = (Screen.height - height) * 0.5f;
            DrawRect(new Rect(left, top, width, height), new Color(0.05f, 0.062f, 0.058f, 0.98f));
            DrawBorder(new Rect(left, top, width, height), new Color(0.95f, 0.68f, 0.15f), 2f);

            GUI.Label(new Rect(left + 26f, top + 24f, width - 52f, 42f), "行动暂停", new GUIStyle(titleStyle) { fontSize = 32 });
            GUI.Label(
                new Rect(left + 26f, top + 78f, width - 52f, 105f),
                "WASD 移动    Shift 奔跑    Z 战术飞扑    G 肘击\n鼠标左键 射击 / 右键瞄准    R 换弹\n1 主武器 / 2 副武器 / 3 战术武器 / 4 切换投掷物",
                bodyStyle);

            GUI.Label(
                new Rect(left + 26f, top + 185f, width - 52f, 28f),
                "设置",
                subtitleStyle);

            GUI.Label(
                new Rect(left + 26f, top + 228f, 170f, 26f),
                "正常灵敏度",
                bodyStyle);
            float normal = GUI.HorizontalSlider(
                new Rect(left + 196f, top + 232f, width - 330f, 20f),
                game.NormalSensitivity,
                0f,
                1f);
            game.NormalSensitivity = normal;
            GUI.Label(
                new Rect(left + width - 116f, top + 226f, 84f, 28f),
                normal.ToString("F2"),
                new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleRight });

            GUI.Label(
                new Rect(left + 26f, top + 274f, 170f, 26f),
                "瞄准灵敏度",
                bodyStyle);
            float aiming = GUI.HorizontalSlider(
                new Rect(left + 196f, top + 278f, width - 330f, 20f),
                game.AimSensitivity,
                0f,
                1f);
            game.AimSensitivity = aiming;
            GUI.Label(
                new Rect(left + width - 116f, top + 272f, 84f, 28f),
                aiming.ToString("F2"),
                new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleRight });

            if (GUI.Button(
                new Rect(left + width - 154f, top + 326f, 120f, 34f),
                "恢复默认",
                buttonStyle))
            {
                game.NormalSensitivity = 0.55f;
                game.AimSensitivity = 0.35f;
            }

            if (GUI.Button(new Rect(left + 28f, top + 386f, width - 56f, 46f), "继续行动", buttonStyle))
            {
                game.ResumeGame();
            }

            if (GUI.Button(new Rect(left + 28f, top + 444f, width - 56f, 42f), "返回任务菜单", buttonStyle))
            {
                game.ReturnToMenu();
            }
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
                new GUIStyle(titleStyle)
                {
                    fontSize = 38,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = accent }
                });

            string result = game.State == GameState.Victory
                ? "所有敌方设施已摧毁，撤离信标确认回收。"
                : "增援信号中断。调整武器与路线后再次部署。";
            GUI.Label(
                new Rect(left + 56f, top + 105f, width - 112f, 56f),
                result,
                new GUIStyle(centerStyle) { fontSize = 19 });

            if (GUI.Button(new Rect(left + 48f, top + 198f, (width - 116f) * 0.5f, 50f), "再次部署", buttonStyle))
            {
                game.StartMission(
                    game.SelectedDifficulty,
                    game.SelectedPrimary,
                    game.SelectedSecondary,
                    game.SelectedTactical,
                    game.SelectedFaction);
            }

            if (GUI.Button(new Rect(left + 68f + (width - 116f) * 0.5f, top + 198f, (width - 116f) * 0.5f, 50f), "返回菜单", buttonStyle))
            {
                game.ReturnToMenu();
            }
        }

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
