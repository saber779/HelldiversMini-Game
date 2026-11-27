using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class HudController
    {
        private readonly Texture2D[] terrainMapTextures = new Texture2D[2];

        internal static void DeploymentLayout(Vector2 canvas, out Rect map, out Rect info)
        {
            float width = Mathf.Min(canvas.x - 40f, 1480f), left = (canvas.x - width) * .5f;
            float totalWidth = Mathf.Min(width, Mathf.Min(canvas.y-178f,820f)+480f);
            left = (canvas.x-totalWidth)*.5f;
            float mapSize = Mathf.Min(canvas.y-178f,totalWidth-330f,820f);
            map = new Rect(left,106f,mapSize,mapSize);
            info = new Rect(map.xMax+18f,map.y,totalWidth-mapSize-18f,map.height);
        }

        internal static float DeploymentFooterTop(float canvasHeight, Rect map) => Mathf.Min(canvasHeight-58f,map.yMax+16f);

        private void DrawDeploymentPresentation()
        {
            Matrix4x4 matrix = GUI.matrix; Color background = GUI.backgroundColor;
            float scale = Mathf.Min(1f, UiWidth / 960f, UiHeight / 640f);
            Vector2 canvas = new Vector2(UiWidth / scale, UiHeight / scale);
            GUI.matrix = matrix * Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUI.backgroundColor = new Color(.15f, .20f, .18f);
            DrawRect(new Rect(0, 0, canvas.x, canvas.y), new Color(.016f, .025f, .029f, .99f));
            DeploymentLayout(canvas, out Rect map, out Rect info);
            DrawRect(new Rect(map.x, 25f, 4f, 57f), EquipmentGold);
            GUI.Label(new Rect(map.x+18f,16f,map.width+info.width-174f,46f),game.Lan.Online ? "选择个人落点" : "选择落地点",CachedStyle(200,titleStyle,fontSize:32));
            GUI.Label(new Rect(info.xMax-150f,25f,150f,38f),"02 / 落点",CachedStyle(424,centerStyle,fontSize:16,color:EquipmentGold));
            GUI.Label(new Rect(map.x + 18f, 65f, map.width + info.width, 26f), GameContent.GetFactionName(game.SelectedFaction)
                + "  ·  " + GameContent.GetDifficulty(game.SelectedDifficulty).Name + "  ·  " + MissionOperation.Name(game.SelectedMissionType), smallStyle);
            DrawTacticalMap(map, true, game.SelectedFaction, game.SelectedDifficulty);
            DrawRect(new Rect(map.x + 9f, map.y + 9f, 36f, 30f), new Color(.02f, .04f, .05f, .9f));
            GUI.Label(new Rect(map.x + 9f, map.y + 9f, 36f, 30f), "N ↑", CachedStyle(201, centerStyle, fontSize: 13, color: Color.white));
            float scaleWidth = map.width * 100f / (MissionBuilder.MapHalfExtent * 2f);
            DrawRect(new Rect(map.x + 12f, map.yMax - 17f, scaleWidth, 2f), Color.white);
            GUI.Label(new Rect(map.x + 12f, map.yMax - 41f, 110f, 23f), "100 m", CachedStyle(202, smallStyle, fontSize: 12, color: Color.white));
            Vector2 cursor = Event.current.mousePosition;
            if (map.Contains(cursor))
            {
                Vector2 point = MapScreenToWorld(map, cursor);
                bool valid = MissionBuilder.IsValidLandingPoint(point, game.SelectedFaction, GameContent.GetDifficulty(game.SelectedDifficulty).ObjectiveCount);
                Color color = valid ? new Color(.36f, .96f, .72f) : new Color(1f, .4f, .27f);
                DrawBorder(new Rect(cursor.x - 9f, cursor.y - 9f, 18f, 18f), color, 2f);
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
                {
                    deploymentMapMessage = game.SetSelectedLandingPoint(point) ? "已选择干燥、坡度合适的落地点" : "此处无法部署，请避开水域、陡坡与据点中心";
                    Event.current.Use();
                }
            }
            EquipmentPanel(info, false, EquipmentGold);
            float x = info.x + 20f, width = info.width - 40f;
            GUI.Label(new Rect(x, info.y + 16f, width, 26f), "部署简报", subtitleStyle);
            GUI.Label(new Rect(x, info.y + 55f, width, 58f), game.Lan.Online ? "标记只为你选定落点。\n开战会部署到各自选定的位置。" : "点击地图选择干燥平坦的地面。\n地图上方为北，蓝色区域为水域。", smallStyle);
            DrawRect(new Rect(x, info.y + 124f, width, 1f), new Color(.2f, .3f, .32f));
            GUI.Label(new Rect(x, info.y + 140f, width, 24f), game.HasSelectedLandingPoint ? "● 落地点可部署" : "○ 等待选择落地点", CachedStyle(203, bodyStyle, fontSize: 18, color: EquipmentGold));
            if (game.HasSelectedLandingPoint)
            {
                Vector2 point = game.SelectedLandingPoint;
                float nearest = float.MaxValue;
                for (int i = 0; i < GameContent.GetDifficulty(game.SelectedDifficulty).ObjectiveCount; i++)
                    nearest = Mathf.Min(nearest, Vector2.Distance(point, MissionBuilder.GetObjectiveCoordinate(i)));
                GUI.Label(new Rect(x, info.y + 178f, width, 72f), "X  " + Mathf.RoundToInt(point.x) + "    Z  " + Mathf.RoundToInt(point.y)
                    + "\n距最近据点  " + Mathf.RoundToInt(nearest) + " m\n" + (nearest < 55f ? "靠近敌方据点，落地后注意警戒。" : "落地地形合适，请留意敌方巡逻。"), CachedStyle(204, smallStyle, fontSize: 14));
            }
            GUI.Label(new Rect(x, info.y + 267f, width, 64f), "图例   L 落地点    E 撤离区\n橙 / 绿 据点    青色 行动目标", CachedStyle(205, smallStyle, fontSize: 13, color: EquipmentMuted));
            if (!string.IsNullOrEmpty(deploymentMapMessage))
                GUI.Label(new Rect(x, info.yMax - 68f, width, 58f), deploymentMapMessage, CachedStyle(206, smallStyle, fontSize: 14, wordWrap: true, color: EquipmentGold));
            float bottom = DeploymentFooterTop(canvas.y,map);
            GUIStyle regular = CachedStyle(207, buttonStyle, fontSize: 16, padding: stanceButtonPadding, alignment: TextAnchor.MiddleCenter);
            GUIStyle confirm = CachedStyle(208, selectedButtonStyle, fontSize: 16, padding: stanceButtonPadding, alignment: TextAnchor.MiddleCenter);
            if (GUI.Button(new Rect(map.x,bottom,170f,44f),game.Lan.Client ? "← 返回联机大厅" : "← 返回任务选择",regular))
            {
                if (game.Lan.Client) game.ShowLanLobby(); else game.OpenMissionSelection();
            }
            if (GUI.Button(new Rect(info.x,bottom,(info.width-12f)*.5f,44f),"随机安全点",regular))
            { game.SelectRandomLandingPoint(); deploymentMapMessage = "已选择随机安全落地点"; }
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && game.HasSelectedLandingPoint;
            if (GUI.Button(new Rect(info.center.x+6f,bottom,(info.width-12f)*.5f,44f),"继续配装 →",confirm)) game.OpenLoadoutMenu();
            GUI.enabled = enabled; GUI.matrix = matrix; GUI.backgroundColor = background;
        }

        private void DrawMapTerrain(Rect rect, MissionFaction faction)
        {
            int index = (int)faction;
            Texture2D texture = terrainMapTextures[index];
            if (texture == null)
            {
                // Static designed terrain is baked once per faction, never sampled every GUI event.
                const int n = 192;
                float[] heights = new float[n * n];
                float extent = MissionBuilder.MapHalfExtent * 2f;
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    heights[y * n + x] = MissionBuilder.GetPreviewSurfaceHeight(new Vector2(x / (n - 1f) * extent - extent * .5f, y / (n - 1f) * extent - extent * .5f), faction);
                // Remove subpixel terrain noise from this cartographic view only.
                float[] smoothed = new float[heights.Length];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float total = 0;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                        total += heights[Mathf.Clamp(y + dy, 0, n - 1) * n + Mathf.Clamp(x + dx, 0, n - 1)] * (dx == 0 ? 2 : 1) * (dy == 0 ? 2 : 1);
                    smoothed[y * n + x] = total / 16f;
                }
                heights = smoothed;
                Color[] pixels = new Color[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float h = heights[y * n + x];
                    float dx = heights[y * n + Mathf.Min(n - 1, x + 1)] - heights[y * n + Mathf.Max(0, x - 1)];
                    float dz = heights[Mathf.Min(n - 1, y + 1) * n + x] - heights[Mathf.Max(0, y - 1) * n + x];
                    float shade = Mathf.Clamp(.8f - dx * .035f + dz * .045f, .5f, 1.1f);
                    Color low = faction == MissionFaction.Automatons ? new Color(.11f, .15f, .17f) : new Color(.10f, .17f, .15f);
                    Color high = faction == MissionFaction.Automatons ? new Color(.31f, .29f, .24f) : new Color(.3f, .34f, .23f);
                    Color color = Color.Lerp(low, high, Mathf.InverseLerp(-2f, 16f, h)) * shade;
                    // Suppress lines on flat terrain; contour width accounts for sampling footprint.
                    float contour = Mathf.Abs(Mathf.Repeat(h + 1.5f, 3f) - 1.5f);
                    float gradient = Mathf.Sqrt(dx * dx + dz * dz);
                    float line = (1f - Mathf.SmoothStep(.06f, .17f + gradient * .2f, contour)) * Mathf.SmoothStep(.18f, .55f, gradient);
                    color = Color.Lerp(color, new Color(.46f, .57f, .51f), line * .28f);
                    color.a = 1; pixels[y * n + x] = color;
                }
                texture = new Texture2D(n, n, TextureFormat.RGB24, false) { name = "Tactical terrain " + faction, wrapMode = TextureWrapMode.Clamp };
                texture.SetPixels(pixels); texture.Apply(false, true); terrainMapTextures[index] = texture;
            }
            GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill);
        }
    }
}
