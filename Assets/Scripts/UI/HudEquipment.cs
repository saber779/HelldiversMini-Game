using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class HudController
    {
        private static readonly Color EquipmentGold = new Color(1f, .77f, .24f);
        private static readonly Color EquipmentMuted = new Color(.59f, .68f, .67f);
        private readonly Dictionary<string, Texture2D> equipmentPreviews = new Dictionary<string, Texture2D>();
        private int basicWeaponTab;
        private readonly Vector2[] weaponScroll=new Vector2[3];
        private Vector2 supportScroll;
        private StratagemType inspectedSupport;
        private bool hasInspectedSupport;

        private Texture2D EquipmentPreview(string key)
        {
            if (!equipmentPreviews.TryGetValue(key, out Texture2D preview))
            {
                preview = Resources.Load<Texture2D>("UI/Equipment/" + key);
                equipmentPreviews[key] = preview;
            }
            return preview;
        }

        internal static void EquipmentLayout(Vector2 size, float top, out Rect grid, out Rect detail)
        {
            float detailWidth = Mathf.Clamp(size.x * .36f, 300f, 480f);
            grid = new Rect(0, top, size.x - detailWidth - 18f, size.y - top);
            detail = new Rect(grid.xMax + 18f, top, detailWidth, grid.height);
        }

        private void DrawEquipmentBasic(Vector2 size)
        {
            float top=0f;
            for (int tab = 0; tab < 2; tab++)
                if (GUI.Button(new Rect(tab * 148f, top, 140f, 30f), tab == 0 ? "主武器  [" + GameSettings.Hint(GameAction.Primary) + "]" : "副武器  [" + GameSettings.Hint(GameAction.Secondary) + "]",
                    CachedStyle(178 + tab, basicWeaponTab == tab ? selectedButtonStyle : buttonStyle, fontSize: 15,
                        alignment: TextAnchor.MiddleCenter, padding: stanceButtonPadding, color: basicWeaponTab == tab ? EquipmentGold : Color.white))) basicWeaponTab = tab;
            WeaponSlot slot = basicWeaponTab == 0 ? WeaponSlot.Primary : WeaponSlot.Secondary;
            DrawEquipmentWeapons(size, top + 40f, slot);
        }

        private void DrawEquipmentTactical(Vector2 size)
        {
            GUI.Label(new Rect(0, 0, size.x, 30f), "战术武器  /  输入战备指令 → 投出信标 → 领取后按 [" + GameSettings.Hint(GameAction.Tactical) + "] 使用", subtitleStyle);
            DrawEquipmentWeapons(size, 44f, WeaponSlot.Tactical);
        }

        internal static float EquipmentTileHeight(Rect grid){return Mathf.Clamp((grid.height-40f)*.5f,164f,246f);}
        private void DrawEquipmentWeapons(Vector2 size, float top, WeaponSlot slot)
        {
            EquipmentLayout(size, top, out Rect grid, out Rect detail);
            WeaponType[] choices = GameContent.GetWeaponChoices(slot);
            float height=EquipmentTileHeight(grid),width=(grid.width-30f)*.5f;
            Rect viewport=new Rect(grid.x,grid.y,grid.width,grid.height-28f);
            float contentHeight=Mathf.Ceil(choices.Length/2f)*(height+10f)-10f;
            int index=(int)slot;
            weaponScroll[index]=GUI.BeginScrollView(viewport,weaponScroll[index],new Rect(0,0,grid.width-20f,contentHeight),false,true);
            for(int i=0;i<choices.Length;i++)
                DrawEquipmentWeaponTile(new Rect(i%2*(width+10f),i/2*(height+10f),width,height),slot,choices[i]);
            GUI.EndScrollView();
            GUI.Label(new Rect(grid.x,grid.yMax-24f,grid.width,24f),choices.Length+" 件装备 · 滚轮浏览 / 拖动滚动条 · 点击卡片装备",CachedStyle(180,smallStyle,fontSize:12));
            DrawEquipmentWeaponDetail(detail, game.GetSelectedWeapon(slot), slot);
        }

        private void EquipmentPanel(Rect rect, bool selected, Color accent)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            DrawRect(rect, selected ? new Color(.11f, .15f, .16f) : hover ? new Color(.09f, .12f, .13f) : new Color(.045f, .065f, .072f));
            DrawBorder(rect, selected ? accent : new Color(.19f, .27f, .29f), selected ? 2f : 1f);
            if (selected) DrawRect(new Rect(rect.x, rect.y, 3f, rect.height), accent);
        }

        private void DrawEquipmentWeaponTile(Rect rect, WeaponSlot slot, WeaponType type)
        {
            WeaponSpec spec = GameContent.GetWeapon(type);
            bool selected = game.GetSelectedWeapon(slot) == type;
            EquipmentPanel(rect, selected, EquipmentGold);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) game.SetSelectedWeapon(slot, type);
            GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 35f), spec.Name,
                CachedStyle(182, bodyStyle, fontSize: rect.width < 270f ? 14 : 17, fontStyle: FontStyle.Bold,
                    alignment: TextAnchor.UpperLeft, color: selected ? EquipmentGold : new Color(.9f, .94f, .93f)));
            Texture2D preview = EquipmentPreview(type.ToString());
            float imageTop = rect.y + 41f, imageHeight = Mathf.Max(24f, rect.height - 67f);
            if (preview != null) GUI.DrawTexture(new Rect(rect.x + 12f, imageTop, rect.width - 24f, imageHeight), preview, ScaleMode.ScaleToFit, true);
            DrawRect(new Rect(rect.x + 10f, rect.yMax - 28f, rect.width - 20f, 1f), new Color(.22f, .29f, .3f));
            GUI.Label(new Rect(rect.x + 10f, rect.yMax - 28f, rect.width - 20f, 24f), selected ? "● 已装备" : "穿甲 " + GameContent.GetArmorName(spec.Penetration) + "  ·  " + spec.MagazineSize + " 发",
                CachedStyle(183, smallStyle, fontSize: 12, color: selected ? EquipmentGold : EquipmentMuted));
        }

        private void DrawEquipmentWeaponDetail(Rect rect, WeaponType type, WeaponSlot slot)
        {
            EquipmentPanel(rect, false, EquipmentGold);
            float x = rect.x + 18f, width = rect.width - 36f;
            bool compact = rect.height < 420f;
            WeaponSpec spec = GameContent.GetWeapon(type);
            GUI.Label(new Rect(x, rect.y + 10f, width, 22f), (slot == WeaponSlot.Tactical ? "三号位" : slot == WeaponSlot.Primary ? "主武器" : "副武器")+"  /  "+WeaponHandling.Get(type).Name,
                CachedStyle(184, smallStyle, fontSize: 12, color: EquipmentGold));
            GUI.Label(new Rect(x, rect.y + 36f, width, 48f), spec.Name, CachedStyle(185, bodyStyle, fontSize: 20, fontStyle: FontStyle.Bold, color: Color.white));
            float y = rect.y + (compact ? 76f : 90f);
            if (!compact)
            {
                Texture2D preview = EquipmentPreview(type.ToString());
                if (preview != null) GUI.DrawTexture(new Rect(x, y, width, 95f), preview, ScaleMode.ScaleToFit, true);
                y += 105f;
            }
            GUI.Label(new Rect(x, y, width, compact ? 38f : 52f), spec.Description, CachedStyle(186, smallStyle, fontSize: compact ? 12 : 14, wordWrap: true));
            y += compact ? 40f : 60f;
            GUI.Label(new Rect(x, y, width, 22f), "穿甲 " + GameContent.GetArmorName(spec.Penetration) + "  ·  有效射程 " + WeaponBallistics.EffectiveRange(type) + " m", CachedStyle(187, smallStyle, fontSize: 12, color: EquipmentMuted));
            y += compact ? 25f : 30f;
            float spacing = compact ? 31f : 42f;
            DrawEquipmentStat(x, y, width, "单发伤害  " + Mathf.RoundToInt(spec.Damage * spec.PelletCount), Mathf.Log10(1f + spec.Damage * spec.PelletCount) / 3.3f, spec.Accent);
            DrawEquipmentStat(x, y + spacing, width, "射速  " + Mathf.RoundToInt(60f / spec.FireInterval) + " RPM", (60f / spec.FireInterval) / 1200f, spec.Accent);
            DrawEquipmentStat(x, y + spacing * 2, width, "弹容量  " + spec.MagazineSize + "  /  备弹 " + spec.ReserveAmmo, spec.MagazineSize / 150f, spec.Accent);
            DrawEquipmentStat(x, y + spacing * 3, width, GameContent.GetRecoilDisplay(type), GameContent.GetRecoilBarValue(type), EquipmentGold);
        }

        private void DrawEquipmentStat(float x, float y, float width, string label, float value, Color color)
        {
            GUI.Label(new Rect(x, y, width, 21f), label, CachedStyle(188, smallStyle, fontSize: 12));
            DrawBar(new Rect(x, y + 23f, width, 7f), Mathf.Clamp01(value), color);
        }

        private void DrawEquipmentSupport(Vector2 size)
        {
            GUI.Label(new Rect(0, 0, size.x, 30f), "火力支援  /  自选 0–4 项行动支援", subtitleStyle);
            float slotWidth = (size.x - 24f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                Rect r = new Rect(i * (slotWidth + 8f), 38f, slotWidth, 31f);
                DrawRect(r, new Color(.08f, .11f, .12f));
                GUI.Label(new Rect(r.x + 8f, r.y + 4f, r.width - 16f, 25f), (i + 1) + "  " + (i < game.SelectedSupports.Count ? SupportCatalog.Name(game.SelectedSupports[i]) : "空槽位"),
                    CachedStyle(189, smallStyle, fontSize: 12, color: i < game.SelectedSupports.Count ? EquipmentGold : EquipmentMuted));
            }
            EquipmentLayout(size, 82f, out Rect grid, out Rect detail);
            float width=(grid.width-30f)*.5f,height=EquipmentTileHeight(grid);
            supportScroll=GUI.BeginScrollView(new Rect(grid.x,grid.y,grid.width,grid.height-28f),supportScroll,
                new Rect(0,0,grid.width-20f,Mathf.Ceil(SupportCatalog.Offensive.Length/2f)*(height+10f)-10f),false,true);
            for (int i = 0; i < SupportCatalog.Offensive.Length; i++)
            {
                StratagemType type = SupportCatalog.Offensive[i];
                bool selected = game.SelectedSupports.Contains(type);
                Rect card = new Rect(i % 2 * (width + 10f), i / 2 * (height + 10f), width, height);
                EquipmentPanel(card, hasInspectedSupport && type == inspectedSupport, EquipmentGold);
                if (GUI.Button(card, GUIContent.none, GUIStyle.none)) { inspectedSupport = type; hasInspectedSupport = true; }
                DrawSupportPattern(new Rect(card.x + 10f, card.y + 12f, 54f, 54f), type);
                GUI.Label(new Rect(card.x + 72f, card.y + 10f, width - 82f, 44f), SupportCatalog.Name(type), CachedStyle(190, bodyStyle, fontSize: 15, fontStyle: FontStyle.Bold, color: Color.white));
                GUI.Label(new Rect(card.x + 12f, card.y + 70f, width - 24f, 28f), StratagemSystem.SequenceText(type), CachedStyle(191, bodyStyle, fontSize: 19, color: EquipmentGold));
                GUI.Label(new Rect(card.x + 12f, card.yMax - 29f, width - 24f, 24f), selected ? "● 已装入支援槽" : "冷却 " + SupportCatalog.Cooldown(type) + " 秒", CachedStyle(192, smallStyle, fontSize: 12, color: selected ? EquipmentGold : EquipmentMuted));
            }
            GUI.EndScrollView();
            GUI.Label(new Rect(grid.x,grid.yMax-24f,grid.width,24f),"滚轮浏览全部支援 · 点击查看，再装入支援槽",CachedStyle(180,smallStyle,fontSize:12));
            EquipmentPanel(detail, false, EquipmentGold);
            float dx = detail.x + 18f, dw = detail.width - 36f;
            if (!hasInspectedSupport)
            {
                GUI.Label(new Rect(dx, detail.y + 24f, dw, 48f), "选择你的火力支援", subtitleStyle);
                GUI.Label(new Rect(dx, detail.y + 90f, dw, 120f), "点击左侧任一道具查看说明，再自行装入支援槽。\n\n没有默认装备，也可以不携带火力支援。", bodyStyle);
                return;
            }
            GUI.Label(new Rect(dx, detail.y + 12f, dw, 24f), "打击方案  /  " + (IsEagleSupport(inspectedSupport) ? "空中支援" : "轨道支援"), CachedStyle(193, smallStyle, color: EquipmentGold, fontSize: 12));
            GUI.Label(new Rect(dx, detail.y + 42f, dw, 48f), SupportCatalog.Name(inspectedSupport), CachedStyle(194, bodyStyle, fontSize: 21, fontStyle: FontStyle.Bold, color: Color.white));
            float contentTop = detail.y + 100f;
            if (detail.height > 420f)
            {
                Texture2D preview = EquipmentPreview(IsEagleSupport(inspectedSupport) ? "SupportAircraft" : "SupportBomb");
                if (preview != null) GUI.DrawTexture(new Rect(dx, contentTop, dw, 100f), preview, ScaleMode.ScaleToFit, true);
                contentTop += 110f;
            }
            GUI.Label(new Rect(dx, contentTop, dw, 75f), SupportCatalog.Description(inspectedSupport), CachedStyle(195, smallStyle, fontSize: 14, wordWrap: true));
            GUI.Label(new Rect(dx, contentTop + 82f, dw, 28f), StratagemSystem.SequenceText(inspectedSupport), CachedStyle(196, bodyStyle, fontSize: 23, color: EquipmentGold));
            GUI.Label(new Rect(dx, contentTop + 119f, dw, 24f), "冷却 " + SupportCatalog.Cooldown(inspectedSupport) + " 秒 · 按 " + GameSettings.Hint(GameAction.Stratagem) + " 输入指令", CachedStyle(197, smallStyle, fontSize: 12));
            bool equipped = game.SelectedSupports.Contains(inspectedSupport);
            bool canChange = equipped || game.SelectedSupports.Count < 4;
            GUI.enabled = canChange;
            if (GUI.Button(new Rect(dx, detail.yMax - 55f, dw, 38f), equipped ? "从支援槽移除" : "装入支援槽", selectedButtonStyle))
            {
                if (equipped) game.SelectedSupports.Remove(inspectedSupport); else game.SelectedSupports.Add(inspectedSupport);
            }
            GUI.enabled = true;
            if (!canChange) GUI.Label(new Rect(dx, detail.yMax - 82f, dw, 24f), "支援槽已满，请先移除一项", CachedStyle(198, smallStyle, fontSize: 12, color: EquipmentGold));
        }

        private static bool IsEagleSupport(StratagemType type)
        {
            return type == StratagemType.EagleAirstrike || type == StratagemType.Eagle500Kg || type == StratagemType.EagleStrafingRun
                || type == StratagemType.EagleNapalm || type == StratagemType.EagleClusterBomb || type == StratagemType.EagleRocketPods;
        }

        private void DrawSupportPattern(Rect rect, StratagemType type)
        {
            DrawBorder(rect, new Color(.25f, .35f, .37f), 1f);
            bool precision = type == StratagemType.OrbitalPrecision || type == StratagemType.Eagle500Kg || type == StratagemType.EagleRocketPods;
            bool line = type == StratagemType.EagleStrafingRun || type == StratagemType.OrbitalWalkingBarrage;
            for (int i = 0; i < (precision ? 1 : 5); i++)
            {
                Vector2 p = rect.center + (precision ? Vector2.zero : line ? new Vector2(0, (i - 2) * 8f) : new Vector2((i - 2) * 8f, i % 2 * 9f - 5f));
                DrawMapDot(p, EquipmentGold, precision ? 16f : 7f);
            }
            DrawRect(new Rect(rect.center.x - 1f, rect.y + 5f, 1f, 8f), EquipmentMuted);
            DrawRect(new Rect(rect.x + 5f, rect.center.y - 1f, 8f, 1f), EquipmentMuted);
        }
    }
}
