using System;
using System.Collections.Generic;
using System.IO;
using Lingfu.Art;
using Lingfu.Gameplay;
using Lingfu.InputSystemBridge;
using Lingfu.Network;
using Lingfu.Platform;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lingfu.Editor
{
    public static class LingfuSceneBuilder
    {
        private const string RegistryAssetPath = "Assets/Resources/LingfuArtRegistry.asset";
        private const string MainScenePath = "Assets/Scenes/LingfuMain.unity";

        [Serializable]
        private class NineSliceItem { public string file; public float l; public float b; public float r; public float t; }
        [Serializable]
        private class NineSliceTable { public NineSliceItem[] borders; }

        [Serializable]
        private class VerificationReport
        {
            public bool ok;
            public int total_sprites_bound;
            public int nine_slice_expected;
            public int nine_slice_verified;
            public int boards_verified;
            public int cards_catalog_count;
            public int cards_lore_verified;
            public int hand_card_slots_wired;
            public int platform_adapters_verified;
            public bool fairplay_p2w_guard_blocked;
            public bool json_roundtrip_ok;
            public bool event_system_present;
            public long cdn_boot_bytes;
            public bool cdn_boot_under_4mib;
        }

        [MenuItem("灵符对弈/1. 扫描 Assets/Art 并生成联机主场景与自检")]
        public static void BuildAllFromMenu() => BuildAllInternal();

        /// <summary>CLI batchmode entrypoint: -executeMethod Lingfu.Editor.LingfuSceneBuilder.BuildAllFromCli</summary>
        public static void BuildAllFromCli()
        {
            try
            {
                BuildAllInternal();
                Debug.Log("[LingfuSceneBuilder] BuildAllFromCli + SelfChecks SUCCEEDED.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[LingfuSceneBuilder] BuildAllFromCli FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAllInternal()
        {
            EnsureDir("Assets/Resources");
            EnsureDir("Assets/Scenes");
            EnsureDir("IntegrationReports");

            LingfuArtAssetPostprocessor.InvalidateCache();
            string borderFile = Path.Combine(Application.dataPath, "Art/ui/controls/nine_slice_borders.json");
            var expectedNineSlices = new List<string>();
            if (File.Exists(borderFile))
            {
                var table = JsonUtility.FromJson<NineSliceTable>(File.ReadAllText(borderFile));
                if (table?.borders != null)
                {
                    foreach (var b in table.borders)
                    {
                        expectedNineSlices.Add(b.file);
                        string rel = "Assets/Art/ui/controls/" + b.file;
                        if (AssetImporter.GetAtPath(rel) is TextureImporter ti && ti.spriteBorder == Vector4.zero)
                        {
                            AssetDatabase.ImportAsset(rel, ImportAssetOptions.ForceUpdate);
                        }
                    }
                }
            }

            var registry = AssetDatabase.LoadAssetAtPath<LingfuArtRegistry>(RegistryAssetPath);
            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<LingfuArtRegistry>();
                AssetDatabase.CreateAsset(registry, RegistryAssetPath);
            }
            registry.entries.Clear();

            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Art" });
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp == null) continue;
                string key = path.Substring("Assets/Art/".Length).Replace("\\", "/");
                if (key.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || key.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                {
                    key = key.Substring(0, key.Length - 4);
                }
                if (seen.Add(key))
                {
                    registry.entries.Add(new ArtSpriteEntry { key = key, sprite = sp });
                }
            }
            registry.RebuildIndex();
            registry.fallbackSprite = registry.GetSprite("ui/controls/panel_main");
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();

            int nineSliceVerified = 0;
            foreach (string fn in expectedNineSlices)
            {
                string k = "ui/controls/" + Path.GetFileNameWithoutExtension(fn);
                Sprite sp = registry.GetSprite(k);
                if (sp != null && sp.border != Vector4.zero) nineSliceVerified++;
            }

            int boardsVerified = 0;
            for (int i = 1; i <= 6; i++)
            {
                string bid = $"board-{i:D2}";
                if (registry.ContainsKey($"boards/{bid}/background") &&
                    registry.ContainsKey($"boards/{bid}/table") &&
                    registry.ContainsKey($"boards/{bid}/foreground") &&
                    registry.ContainsKey($"boards/{bid}/props"))
                {
                    boardsVerified++;
                }
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.backgroundColor = new Color(0.95f, 0.92f, 0.85f, 1f);
            camGo.tag = "MainCamera";

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            var canvasGo = new GameObject("MainCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            var safeRt = safeGo.AddComponent<RectTransform>();
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;
            safeGo.AddComponent<LingfuSafeAreaFitter>();
            var focusNav = safeGo.AddComponent<LingfuUiFocusNavigator>();

            // 4-Layer 2D Battle Board stack
            Image bgImg = CreateFullImage("BoardLayer_Background", safeGo.transform, registry.GetSprite("boards/board-01/background"));
            Image tblImg = CreateFullImage("BoardLayer_Table", safeGo.transform, registry.GetSprite("boards/board-01/table"));
            Image fgImg = CreateFullImage("BoardLayer_Foreground", safeGo.transform, registry.GetSprite("boards/board-01/foreground"));
            Image propImg = CreateFullImage("BoardLayer_Props", safeGo.transform, registry.GetSprite("boards/board-01/props"));

            // Top Header & Boss Telegraph / Stance Banner & FairPlay Redline Strip
            var topBar = CreateSlicedPanel("TopHeaderBar", safeGo.transform, registry.GetSprite("ui/controls/title_plaque"),
                new Vector2(0.05f, 0.90f), new Vector2(0.95f, 0.98f));
            Text headerTxt = CreateText("HeaderStatusText", topBar.transform, "《灵符对弈》1-5人弹性联机对弈", 26, TextAnchor.MiddleCenter);

            var teleBar = CreateSlicedPanel("BossTelegraphBanner", safeGo.transform, registry.GetSprite("ui/controls/panel_tooltip"),
                new Vector2(0.10f, 0.83f), new Vector2(0.90f, 0.89f));
            Text teleTxt = CreateText("TelegraphBannerText", teleBar.transform, "首领提前一整轮点名预告 / 公平轮换易势提示区", 20, TextAnchor.MiddleCenter);

            var fpBar = CreateSlicedPanel("FairPlayBanner", safeGo.transform, registry.GetSprite("ui/controls/list_row--normal"),
                new Vector2(0.16f, 0.78f), new Vector2(0.84f, 0.82f));
            Text fpTxt = CreateText("FairPlayBadgeText", fpBar.transform, "不肝 · 不氪(0数值) · 不像上班 · 1-5人随时开战", 18, TextAnchor.MiddleCenter);

            // Hero & Boss Portraits
            Image heroImg = CreateAnchoredImage("HeroPortrait", safeGo.transform, registry.GetSprite("characters/hero-01/avatar-512"),
                new Vector2(0.02f, 0.22f), new Vector2(0.13f, 0.44f));
            Image bossImg = CreateAnchoredImage("BossPortrait", safeGo.transform, registry.GetSprite("characters/enemy-01/avatar-512"),
                new Vector2(0.87f, 0.54f), new Vector2(0.98f, 0.76f));

            // Bottom HUD Panel + Log
            var botPanel = CreateSlicedPanel("BottomHudPanel", safeGo.transform, registry.GetSprite("ui/controls/panel_main"),
                new Vector2(0.03f, 0.01f), new Vector2(0.97f, 0.14f));
            Text handTxt = CreateText("HandSummaryText", botPanel.transform, "手牌与灵气区（就绪）", 20, TextAnchor.UpperCenter);
            Text logTxt = CreateText("BattleLogText", botPanel.transform, "等待开始 1-5 人弹性对弈...", 18, TextAnchor.LowerCenter);

            // 4 Interactive Playable Hand Card Slots with Real Card Art + Spring Borders
            Sprite cardPanelSp = registry.GetSprite("ui/controls/panel_modal");
            var handBtns = new Button[4];
            var handImgs = new Image[4];
            var handLbls = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                float x0 = 0.24f + i * 0.135f;
                var slotImg = CreateSlicedPanel($"HandCardSlot_{i + 1}", safeGo.transform, cardPanelSp,
                    new Vector2(x0, 0.15f), new Vector2(x0 + 0.12f, 0.34f));
                handBtns[i] = slotImg.gameObject.AddComponent<Button>();
                handImgs[i] = CreateAnchoredImage("Art", slotImg.transform, registry.GetSprite("cards/art/collectible-f01-minion-01"),
                    new Vector2(0.10f, 0.36f), new Vector2(0.90f, 0.92f));
                handLbls[i] = CreateText("Label", slotImg.transform, $"手牌 {i + 1}", 16, TextAnchor.LowerCenter);
                focusNav.Register(handBtns[i]);
            }

            // Action Buttons (all registered in FocusNavigator for Console/Gamepad!)
            Sprite primaryBtnSp = registry.GetSprite("ui/controls/button_primary--normal");
            Sprite secondaryBtnSp = registry.GetSprite("ui/controls/button_secondary--normal");

            Button btnStart = CreateActionButton("BtnStartElastic", safeGo.transform, primaryBtnSp, "1-5人开战",
                new Vector2(0.03f, 0.15f), new Vector2(0.13f, 0.21f));
            Button btnCycleMode = CreateActionButton("BtnCycleMode", safeGo.transform, secondaryBtnSp, "切换模式",
                new Vector2(0.14f, 0.15f), new Vector2(0.23f, 0.21f));
            Button btnPlayCard = CreateActionButton("BtnPlayCard", safeGo.transform, primaryBtnSp, "出牌/换牌",
                new Vector2(0.79f, 0.28f), new Vector2(0.88f, 0.34f));
            Button btnGuard = CreateActionButton("BtnDefendGuard", safeGo.transform, primaryBtnSp, "化劲守势",
                new Vector2(0.89f, 0.28f), new Vector2(0.98f, 0.34f));
            Button btnHeroPower = CreateActionButton("BtnHeroPower", safeGo.transform, secondaryBtnSp, "英雄技(H)",
                new Vector2(0.79f, 0.21f), new Vector2(0.88f, 0.27f));
            Button btnEndTurn = CreateActionButton("BtnEndTurn", safeGo.transform, secondaryBtnSp, "结束回合",
                new Vector2(0.89f, 0.21f), new Vector2(0.98f, 0.27f));
            Button btnBoard = CreateActionButton("BtnSwitchBoard", safeGo.transform, secondaryBtnSp, "切换棋盘",
                new Vector2(0.79f, 0.15f), new Vector2(0.88f, 0.20f));
            Button btnRedPacket = CreateActionButton("BtnRedPacketRain", safeGo.transform, primaryBtnSp, "🧧红包雨",
                new Vector2(0.89f, 0.15f), new Vector2(0.98f, 0.20f));
            Button btnPet = CreateActionButton("BtnTablePet", safeGo.transform, secondaryBtnSp, "招财金蟾",
                new Vector2(0.02f, 0.46f), new Vector2(0.11f, 0.52f));

            foreach (var b in new[] { btnStart, btnCycleMode, btnPlayCard, btnGuard, btnHeroPower, btnEndTurn, btnBoard, btnRedPacket, btnPet })
            {
                focusNav.Register(b);
            }

            var appGo = new GameObject("LingfuGameApp");
            var net = appGo.AddComponent<LingfuNetworkClient>();
            var remote = appGo.AddComponent<LingfuRemoteAssetLoader>();
            var inputCtrl = appGo.AddComponent<LingfuUnifiedInputController>();
            inputCtrl.focusNavigator = focusNav;
            var app = appGo.AddComponent<LingfuGameApp>();
            app.artRegistry = registry;
            app.networkClient = net;
            app.remoteLoader = remote;
            app.inputController = inputCtrl;
            app.boardBackground = bgImg;
            app.boardTable = tblImg;
            app.boardForeground = fgImg;
            app.boardProps = propImg;
            app.heroPortraitImage = heroImg;
            app.bossPortraitImage = bossImg;
            app.headerStatusText = headerTxt;
            app.telegraphBannerText = teleTxt;
            app.battleLogText = logTxt;
            app.handSummaryText = handTxt;
            app.fairPlayBadgeText = fpTxt;
            app.btnStartElastic = btnStart;
            app.btnPlayCard = btnPlayCard;
            app.btnDefendGuard = btnGuard;
            app.btnHeroPower = btnHeroPower;
            app.btnEndTurn = btnEndTurn;
            app.btnCycleMode = btnCycleMode;
            app.btnSwitchBoard = btnBoard;
            app.btnTablePet = btnPet;
            app.btnRedPacketRain = btnRedPacket;
            app.handCardButtons = handBtns;
            app.handCardArtImages = handImgs;
            app.handCardLabels = handLbls;

            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };

            var report = RunSelfChecks(registry.entries.Count, expectedNineSlices.Count, nineSliceVerified, boardsVerified, handBtns.Length, esGo != null);
            string reportPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "IntegrationReports/unity_batch_verification.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Debug.Log("[LingfuSceneBuilder] Verification report: " + JsonUtility.ToJson(report));

            if (!report.ok)
            {
                throw new Exception("Unity automated self-checks reported failure: " + JsonUtility.ToJson(report));
            }
        }

        private static VerificationReport RunSelfChecks(int spritesBound, int nineExpected, int nineVerified, int boardsVerified, int handSlots, bool hasEs)
        {
            IPlatformService[] adapters =
            {
                new DesktopPlatformService("steam"),
                new MobilePlatformService("harmony"),
                new WebMiniGamePlatformService("wechat_minigame"),
                new ConsolePlatformService("switch")
            };
            int adaptersOk = 0;
            bool guardBlocked = false;
            foreach (var a in adapters)
            {
                bool loginOk = false;
                a.Login(t => loginOk = !string.IsNullOrEmpty(t.accountId), _ => { });
                bool blockedP2W = false;
                a.PurchaseItem("illegal_p2w_finisher", 5, false, r => blockedP2W = !r.ok);
                bool gachaBlocked = false;
                a.PurchaseItem("illegal_gacha_frame", 0, true, r => gachaBlocked = !r.ok);
                bool adSkipped = false;
                a.ShowVoluntaryRewardedAd("trial_finisher_1match", true, (ok, skipped) => adSkipped = ok && skipped);
                if (loginOk && blockedP2W && gachaBlocked && adSkipped && a.UsesWebSocketOnly) adaptersOk++;
                if (blockedP2W && gachaBlocked) guardBlocked = true;
            }

            // Extended v2 DTO roundtrip check
            var sample = new BattleSnapshotDto
            {
                type = "state_snapshot",
                room_id = "rm_test_v2",
                mode = "escort_rescue",
                phase = "battle",
                board_id = "board-01",
                active_formation_id = "form_fire",
                current_stance = "spell_stance",
                wuxing_synergy_turn = true,
                banned_card_ids = new[] { "collectible-f01-minion-14" },
                triggered_finisher_id = "finisher_gold_toad",
                last_celebration_banner = "招财红包雨",
                player_count = 5,
                combat_bonus = 0,
                boss = new BossDto { boss_id = "enemy-01", telegraph_kind = "heavy_cleave", exposed = true, escort_alive = true, escort_hp = 12 },
                players = new[] { new PlayerBattleDto { player_id = "p1", seal_id = "seal_mirror", card_frame_id = "card_frame_spring_foil", table_pet_id = "table_pet_gold_toad", hand = new[] { new CardInstanceDto { instance_id = "ci_1", card_id = "system-compensation-01", name = "借气符", lore = "后手灵符" } } } }
            };
            var back = JsonUtility.FromJson<BattleSnapshotDto>(JsonUtility.ToJson(sample));
            bool roundtripOk = back != null && back.wuxing_synergy_turn && back.triggered_finisher_id == "finisher_gold_toad" &&
                               back.boss != null && back.boss.exposed && back.boss.escort_alive &&
                               back.banned_card_ids != null && back.banned_card_ids.Length == 1 &&
                               back.players != null && back.players[0].seal_id == "seal_mirror";

            int catalogCount = 0;
            int loreCount = 0;
            string catalogPath = Path.Combine(Application.streamingAssetsPath, "cards_catalog.json");
            if (File.Exists(catalogPath))
            {
                var cat = JsonUtility.FromJson<CardCatalogDto>(File.ReadAllText(catalogPath));
                if (cat?.cards != null)
                {
                    catalogCount = cat.cards.Length;
                    foreach (var c in cat.cards)
                    {
                        if (!string.IsNullOrEmpty(c.lore) && !string.IsNullOrEmpty(c.voice_line)) loreCount++;
                    }
                }
            }

            long bootBytes = 0;
            bool bootUnder4M = false;
            string cdnPath = Path.Combine(Application.streamingAssetsPath, "cdn_manifest.json");
            if (File.Exists(cdnPath))
            {
                var cdn = JsonUtility.FromJson<CdnManifestDto>(File.ReadAllText(cdnPath));
                if (cdn != null)
                {
                    bootBytes = cdn.boot_bytes;
                    bootUnder4M = cdn.boot_bytes > 0 && cdn.boot_bytes <= 4L * 1024L * 1024L;
                }
            }

            bool allOk = spritesBound > 200 &&
                         nineExpected > 0 && nineVerified == nineExpected &&
                         boardsVerified == 6 &&
                         catalogCount == 121 &&
                         loreCount == 121 &&
                         handSlots == 4 &&
                         adaptersOk == 4 &&
                         guardBlocked &&
                         roundtripOk &&
                         hasEs &&
                         bootUnder4M;

            return new VerificationReport
            {
                ok = allOk,
                total_sprites_bound = spritesBound,
                nine_slice_expected = nineExpected,
                nine_slice_verified = nineVerified,
                boards_verified = boardsVerified,
                cards_catalog_count = catalogCount,
                cards_lore_verified = loreCount,
                hand_card_slots_wired = handSlots,
                platform_adapters_verified = adaptersOk,
                fairplay_p2w_guard_blocked = guardBlocked,
                json_roundtrip_ok = roundtripOk,
                event_system_present = hasEs,
                cdn_boot_bytes = bootBytes,
                cdn_boot_under_4mib = bootUnder4M
            };
        }

        private static Image CreateFullImage(string name, Transform parent, Sprite sp) =>
            CreateAnchoredImage(name, parent, sp, Vector2.zero, Vector2.one);

        private static Image CreateAnchoredImage(string name, Transform parent, Sprite sp, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = (min != Vector2.zero || max != Vector2.one);
            return img;
        }

        private static Image CreateSlicedPanel(string name, Transform parent, Sprite sp, Vector2 min, Vector2 max)
        {
            var img = CreateAnchoredImage(name, parent, sp, min, max);
            img.preserveAspect = false;
            img.type = Image.Type.Sliced;
            return img;
        }

        private static Button CreateActionButton(string name, Transform parent, Sprite sp, string label, Vector2 min, Vector2 max)
        {
            var img = CreateSlicedPanel(name, parent, sp, min, max);
            var btn = img.gameObject.AddComponent<Button>();
            CreateText("Label", img.transform, label, 20, TextAnchor.MiddleCenter);
            return btn;
        }

        private static Text CreateText(string name, Transform parent, string text, int fontSize, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(10, 4);
            rt.offsetMax = new Vector2(-10, -4);
            var txt = go.AddComponent<Text>();
            txt.text = text;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = new Color(0.18f, 0.14f, 0.10f, 1f);
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return txt;
        }

        private static void EnsureDir(string relPath)
        {
            Directory.CreateDirectory(Path.Combine(Directory.GetParent(Application.dataPath).FullName, relPath));
        }
    }
}
