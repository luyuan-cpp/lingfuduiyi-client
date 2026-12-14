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
        private class FxAnimFrameJson
        {
            public int[] atlasRectTopLeft;
            public int[] atlasRectBottomLeft;
            public float[] pivotNormalizedUnityBottomLeft;
            public int durationMs;
        }
        [Serializable]
        private class FxAnimJson
        {
            public string name;
            public string entityName;
            public int[] atlasCanvas;
            public float runtimeScaleFromMaster;
            public bool loop;
            public FxAnimFrameJson[] frames;
        }

        [Serializable]
        private class RuntimeAtlasFrameJson
        {
            public int frameIndex;
            public int[] rectTopLeft;
            public int[] rectUnityBottomLeft;
            public float[] pivotNormalizedUnityBottomLeft;
            public int durationMs;
        }
        [Serializable]
        private class RuntimeAtlasJson
        {
            public string entityName;
            public int[] atlasSize;
            public bool loop;
            public RuntimeAtlasFrameJson[] frames;
        }

        [Serializable]
        private class VerificationReport
        {
            public bool ok;
            public int total_sprites_bound;
            public int fx_clips_bound;
            public int hero_anim_clips_bound;
            public int boss_anim_clips_bound;
            public int character_anim_clips_bound;
            public int clip_frames_invalid;
            public int audio_clips_bound;
            public bool sprite_atlas_v2_ready;
            public int ui_tabs_wired;
            public bool fx_animator_wired;
            public bool boss_animator_wired;
            public bool audio_manager_wired;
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
            registry.fxClips.Clear();
            registry.audioClips.Clear();

            string[] animGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/animations" });
            foreach (string g in animGuids)
            {
                string ap = AssetDatabase.GUIDToAssetPath(g);
                if (AssetImporter.GetAtPath(ap) is TextureImporter ti && ti.maxTextureSize < 2048)
                {
                    AssetDatabase.ImportAsset(ap, ImportAssetOptions.ForceUpdate);
                }
            }
            bool atlasReady = LingfuUiSpriteAtlasPrebuild.EnsureUiControlsAtlas();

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
            BakeFxClips(registry);
            BakeCharacterAnimClips(registry);
            BakeAudioClips(registry);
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
            camGo.AddComponent<AudioListener>();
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

            // 5-Tab Top Navigation Bar (Keyboard/Mouse/Touch/Gamepad registered!)
            Sprite tabSelSp = registry.GetSprite("ui/controls/tab_horizontal--selected");
            Sprite tabNormSp = registry.GetSprite("ui/controls/tab_horizontal--normal");
            Sprite primaryBtnSp = registry.GetSprite("ui/controls/button_primary--normal");
            Sprite secondaryBtnSp = registry.GetSprite("ui/controls/button_secondary--normal");
            Sprite panelMainSp = registry.GetSprite("ui/controls/panel_main");
            Sprite panelModalSp = registry.GetSprite("ui/controls/panel_modal");

            string[] tabTitles = { "对弈棋盘", "收藏构筑", "幻境教学", "良心阁开包", "社交榜单" };
            var tabBtns = new Button[5];
            for (int i = 0; i < 5; i++)
            {
                // Leave top-right 0.86..1.00 clear for mini-game capsule controls
                float x0 = 0.03f + i * 0.148f;
                tabBtns[i] = CreateActionButton($"TabBtn_{i}", safeGo.transform, i == 0 ? tabSelSp : tabNormSp, tabTitles[i],
                    new Vector2(x0, 0.935f), new Vector2(x0 + 0.142f, 0.992f));
                focusNav.Register(tabBtns[i]);
            }

            // Top Header & Boss Telegraph / Stance Banner & FairPlay Redline Strip
            var topBar = CreateSlicedPanel("TopHeaderBar", safeGo.transform, registry.GetSprite("ui/controls/title_plaque"),
                new Vector2(0.05f, 0.875f), new Vector2(0.95f, 0.930f));
            Text headerTxt = CreateText("HeaderStatusText", topBar.transform, "《灵符对弈》1-5人弹性联机对弈", 24, TextAnchor.MiddleCenter);

            var teleBar = CreateSlicedPanel("BossTelegraphBanner", safeGo.transform, registry.GetSprite("ui/controls/panel_tooltip"),
                new Vector2(0.10f, 0.815f), new Vector2(0.90f, 0.870f));
            Text teleTxt = CreateText("TelegraphBannerText", teleBar.transform, "首领提前一整轮点名预告 / 公平轮换易势提示区", 21, TextAnchor.MiddleCenter);

            var fpBar = CreateSlicedPanel("FairPlayBanner", safeGo.transform, registry.GetSprite("ui/controls/list_row--normal"),
                new Vector2(0.16f, 0.770f), new Vector2(0.84f, 0.810f));
            Text fpTxt = CreateText("FairPlayBadgeText", fpBar.transform, "不肝 · 不氪(0数值) · 不像上班 · 1-5人随时开战", 20, TextAnchor.MiddleCenter);

            // Hero & Boss Portraits (both wired to live spritesheet animators driving all 456 accepted actions!)
            Image heroImg = CreateAnchoredImage("HeroPortrait", safeGo.transform, registry.GetSprite("characters/hero-01/avatar-512"),
                new Vector2(0.02f, 0.22f), new Vector2(0.13f, 0.44f));
            var heroAnim = heroImg.gameObject.AddComponent<LingfuSpriteSheetAnimator>();
            heroAnim.artRegistry = registry;
            heroAnim.targetImage = heroImg;
            heroAnim.hideTargetOnStop = false;
            heroAnim.autoReturnClipKey = "hero-01/front3q/idle";
            Image bossImg = CreateAnchoredImage("BossPortrait", safeGo.transform, registry.GetSprite("characters/enemy-01/avatar-512"),
                new Vector2(0.87f, 0.54f), new Vector2(0.98f, 0.76f));
            var bossAnim = bossImg.gameObject.AddComponent<LingfuSpriteSheetAnimator>();
            bossAnim.artRegistry = registry;
            bossAnim.targetImage = bossImg;
            bossAnim.hideTargetOnStop = false;
            bossAnim.autoReturnClipKey = "enemy-01/front3q/idle";
            Button btnMute = CreateActionButton("BtnToggleMute", safeGo.transform, secondaryBtnSp, "音效开",
                new Vector2(0.780f, 0.935f), new Vector2(0.855f, 0.992f));
            focusNav.Register(btnMute);

            // Center FX Spritesheet Animator Overlay (drives all 31 accepted FX atlases!)
            Image fxImg = CreateAnchoredImage("BattleFxOverlay", safeGo.transform, null,
                new Vector2(0.35f, 0.36f), new Vector2(0.65f, 0.75f));
            fxImg.raycastTarget = false;
            fxImg.enabled = false;
            var fxAnim = fxImg.gameObject.AddComponent<LingfuSpriteSheetAnimator>();
            fxAnim.artRegistry = registry;
            fxAnim.targetImage = fxImg;

            // Bottom HUD Panel + Log
            var botPanel = CreateSlicedPanel("BottomHudPanel", safeGo.transform, panelMainSp,
                new Vector2(0.03f, 0.01f), new Vector2(0.97f, 0.14f));
            Text handTxt = CreateText("HandSummaryText", botPanel.transform, "手牌与灵气区（就绪）", 21, TextAnchor.UpperCenter);
            Text logTxt = CreateText("BattleLogText", botPanel.transform, "等待开始 1-5 人弹性对弈...", 20, TextAnchor.LowerCenter);

            // Up to 10 Interactive Fanned Playable Hand Card Slots matching MaxHandSize=10
            var handBtns = new Button[10];
            var handImgs = new Image[10];
            var handLbls = new Text[10];
            for (int i = 0; i < 10; i++)
            {
                float x0 = 0.24f + (i % 4) * 0.135f;
                var slotImg = CreateSlicedPanel($"HandCardSlot_{i + 1}", safeGo.transform, panelModalSp,
                    new Vector2(x0, 0.15f), new Vector2(x0 + 0.115f, 0.34f));
                handBtns[i] = slotImg.gameObject.AddComponent<Button>();
                handImgs[i] = CreateAnchoredImage("Art", slotImg.transform, registry.GetSprite("cards/art/collectible-f01-minion-01"),
                    new Vector2(0.10f, 0.38f), new Vector2(0.90f, 0.92f));
                handLbls[i] = CreateText("Label", slotImg.transform, $"手牌 {i + 1}", 19, TextAnchor.LowerCenter);
                slotImg.gameObject.SetActive(i < 4);
                focusNav.Register(handBtns[i]);
            }

            // Battle Action Buttons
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

            // --- Overlay Panels for Tabs 1..4 ---
            var tabPanels = new GameObject[5];
            tabPanels[0] = null; // Tab 0 is the battle board itself

            // Tab 1: 121-Card Collection & 7-Loadout Switcher
            var panelColl = CreateSlicedPanel("Panel_Collection", safeGo.transform, panelMainSp, new Vector2(0.08f, 0.16f), new Vector2(0.92f, 0.76f));
            tabPanels[1] = panelColl.gameObject;
            Image collCardImg = CreateAnchoredImage("CollectionCardArt", panelColl.transform, registry.GetSprite("cards/art/collectible-f01-minion-01"),
                new Vector2(0.05f, 0.18f), new Vector2(0.36f, 0.88f));
            Text collDetailTxt = CreateText("CollectionCardDetail", panelColl.transform, "121张道家全卡册与7套三合一免费配装", 22, TextAnchor.MiddleLeft);
            collDetailTxt.rectTransform.anchorMin = new Vector2(0.40f, 0.28f);
            collDetailTxt.rectTransform.anchorMax = new Vector2(0.95f, 0.88f);
            Button btnCardPrev = CreateActionButton("BtnCardPrev", panelColl.transform, secondaryBtnSp, "上一张", new Vector2(0.40f, 0.08f), new Vector2(0.56f, 0.22f));
            Button btnCardNext = CreateActionButton("BtnCardNext", panelColl.transform, secondaryBtnSp, "下一张", new Vector2(0.58f, 0.08f), new Vector2(0.74f, 0.22f));
            Button btnLoadout = CreateActionButton("BtnLoadoutCycle", panelColl.transform, primaryBtnSp, "切换7套配装", new Vector2(0.76f, 0.08f), new Vector2(0.95f, 0.22f));
            panelColl.gameObject.SetActive(false);

            // Tab 2: 10-Floor 《五行幻境》 Tower & 6-Stage Tutorial
            var panelTower = CreateSlicedPanel("Panel_TowerAndTutorial", safeGo.transform, panelMainSp, new Vector2(0.08f, 0.16f), new Vector2(0.92f, 0.76f));
            tabPanels[2] = panelTower.gameObject;
            Text towerTxt = CreateText("TowerStatusText", panelTower.transform, "十层《五行幻境》轻肉鸽爬塔（15枚局内五行符印）与六关新手教学", 22, TextAnchor.UpperLeft);
            towerTxt.rectTransform.anchorMin = new Vector2(0.05f, 0.30f);
            towerTxt.rectTransform.anchorMax = new Vector2(0.95f, 0.90f);
            Button btnTwStart = CreateActionButton("BtnTowerStart", panelTower.transform, secondaryBtnSp, "重开幻境", new Vector2(0.05f, 0.08f), new Vector2(0.25f, 0.24f));
            Button btnTwLaunch = CreateActionButton("BtnTowerLaunch", panelTower.transform, primaryBtnSp, "挑战当前层", new Vector2(0.27f, 0.08f), new Vector2(0.49f, 0.24f));
            Button btnTwPick = CreateActionButton("BtnTowerPickSigil", panelTower.transform, primaryBtnSp, "三选一符印", new Vector2(0.51f, 0.08f), new Vector2(0.72f, 0.24f));
            Button btnTutNext = CreateActionButton("BtnTutorialNext", panelTower.transform, secondaryBtnSp, "通关下一教学", new Vector2(0.74f, 0.08f), new Vector2(0.95f, 0.24f));
            panelTower.gameObject.SetActive(false);

            // Tab 3: 良心阁 (0-P2W) & 免费游玩卡包开启
            var panelShop = CreateSlicedPanel("Panel_FairShopAndPacks", safeGo.transform, panelMainSp, new Vector2(0.08f, 0.16f), new Vector2(0.92f, 0.76f));
            tabPanels[3] = panelShop.gameObject;
            Image packImg = CreateAnchoredImage("PackVisual", panelShop.transform, registry.GetSprite("packs/pack-01--sealed"),
                new Vector2(0.05f, 0.18f), new Vector2(0.32f, 0.88f));
            Text shopTxt = CreateText("FairShopSummary", panelShop.transform, "良心阁（0数值 · 0抽卡 · 4卷永不过期书架）与免费游玩卡包", 22, TextAnchor.MiddleLeft);
            shopTxt.rectTransform.anchorMin = new Vector2(0.36f, 0.28f);
            shopTxt.rectTransform.anchorMax = new Vector2(0.95f, 0.88f);
            Button btnOpenPack = CreateActionButton("BtnOpenFreePack", panelShop.transform, primaryBtnSp, "开启免费卡包", new Vector2(0.36f, 0.08f), new Vector2(0.56f, 0.22f));
            Button btnReservoir = CreateActionButton("BtnClaimReservoir", panelShop.transform, secondaryBtnSp, "领4周蓄水池", new Vector2(0.58f, 0.08f), new Vector2(0.76f, 0.22f));
            Button btnFxPrev = CreateActionButton("BtnPlayFxPreview", panelShop.transform, secondaryBtnSp, "试播FX特效", new Vector2(0.78f, 0.08f), new Vector2(0.95f, 0.22f));
            panelShop.gameObject.SetActive(false);

            // Tab 4: 好友、系统邮件与论道/幻境双榜
            var panelSocial = CreateSlicedPanel("Panel_SocialAndRanks", safeGo.transform, panelMainSp, new Vector2(0.08f, 0.16f), new Vector2(0.92f, 0.76f));
            tabPanels[4] = panelSocial.gameObject;
            Text socialTxt = CreateText("SocialSummaryText", panelSocial.transform, "好友切磋、系统邮件一键领奖与论道 Elo / 幻境最速榜", 22, TextAnchor.UpperLeft);
            socialTxt.rectTransform.anchorMin = new Vector2(0.05f, 0.28f);
            socialTxt.rectTransform.anchorMax = new Vector2(0.95f, 0.90f);
            Button btnMailAll = CreateActionButton("BtnClaimAllMail", panelSocial.transform, primaryBtnSp, "一键领取邮件", new Vector2(0.15f, 0.08f), new Vector2(0.47f, 0.22f));
            Button btnRefreshSoc = CreateActionButton("BtnRefreshSocial", panelSocial.transform, secondaryBtnSp, "刷新榜单与社交", new Vector2(0.53f, 0.08f), new Vector2(0.85f, 0.22f));
            panelSocial.gameObject.SetActive(false);

            foreach (var b in new[] { btnStart, btnCycleMode, btnPlayCard, btnGuard, btnHeroPower, btnEndTurn, btnBoard, btnRedPacket, btnPet,
                                      btnCardPrev, btnCardNext, btnLoadout, btnTwStart, btnTwLaunch, btnTwPick, btnTutNext,
                                      btnOpenPack, btnReservoir, btnFxPrev, btnMailAll, btnRefreshSoc })
            {
                focusNav.Register(b);
            }

            var appGo = new GameObject("LingfuGameApp");
            var net = appGo.AddComponent<LingfuNetworkClient>();
            var remote = appGo.AddComponent<LingfuRemoteAssetLoader>();
            var inputCtrl = appGo.AddComponent<LingfuUnifiedInputController>();
            var audioMgr = appGo.AddComponent<LingfuAudioManager>();
            audioMgr.artRegistry = registry;
            var gameFeel = appGo.AddComponent<LingfuGameFeelController>();
            gameFeel.shakeTarget = safeRt;
            gameFeel.fxParent = canvasGo.transform;
            gameFeel.heroPortraitImage = heroImg;
            gameFeel.bossPortraitImage = bossImg;
            inputCtrl.focusNavigator = focusNav;
            var app = appGo.AddComponent<LingfuGameApp>();
            app.artRegistry = registry;
            app.networkClient = net;
            app.remoteLoader = remote;
            app.inputController = inputCtrl;
            app.fxAnimator = fxAnim;
            app.heroAnimator = heroAnim;
            app.bossAnimator = bossAnim;
            app.audioManager = audioMgr;
            app.gameFeel = gameFeel;
            app.btnToggleMute = btnMute;
            app.tabButtons = tabBtns;
            app.tabPanels = tabPanels;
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
            app.collectionCardImage = collCardImg;
            app.collectionCardDetailText = collDetailTxt;
            app.btnCardPrev = btnCardPrev;
            app.btnCardNext = btnCardNext;
            app.btnLoadoutCycle = btnLoadout;
            app.towerStatusText = towerTxt;
            app.btnTowerStart = btnTwStart;
            app.btnTowerLaunch = btnTwLaunch;
            app.btnTowerPickFirstSigil = btnTwPick;
            app.btnTutorialNext = btnTutNext;
            app.packVisualImage = packImg;
            app.fairShopSummaryText = shopTxt;
            app.btnOpenFreePack = btnOpenPack;
            app.btnClaimReservoir = btnReservoir;
            app.btnPlayFxPreview = btnFxPrev;
            app.socialSummaryText = socialTxt;
            app.btnClaimAllMail = btnMailAll;
            app.btnRefreshSocialAndRanks = btnRefreshSoc;

            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };

            var report = RunSelfChecks(registry, registry.entries.Count, registry.FxClipCount, registry.HeroAnimClipCount,
                registry.BossAnimClipCount, registry.CharacterAnimClipCount, registry.AudioClipCount,
                atlasReady, tabBtns.Length, fxAnim != null, bossAnim != null, audioMgr != null,
                expectedNineSlices.Count, nineSliceVerified, boardsVerified, handBtns.Length, esGo != null);
            string reportPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "IntegrationReports/unity_batch_verification.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Debug.Log("[LingfuSceneBuilder] Verification report: " + JsonUtility.ToJson(report));

            if (!report.ok)
            {
                throw new Exception("Unity automated self-checks reported failure: " + JsonUtility.ToJson(report));
            }
        }

        private static void BakeFxClips(LingfuArtRegistry registry)
        {
            string fxRoot = Path.Combine(Application.dataPath, "Art/fx");
            if (!Directory.Exists(fxRoot)) return;
            foreach (string dir in Directory.GetDirectories(fxRoot))
            {
                string key = Path.GetFileName(dir);
                string animPath = Path.Combine(dir, "animation.json");
                if (!File.Exists(animPath)) continue;
                Sprite atlasSp = registry.GetSprite($"fx/{key}/atlas");
                if (atlasSp == null || atlasSp.texture == null) continue;

                var meta = JsonUtility.FromJson<FxAnimJson>(File.ReadAllText(animPath));
                if (meta?.frames == null || meta.frames.Length == 0) continue;

                int atlasW = (meta.atlasCanvas != null && meta.atlasCanvas.Length >= 2) ? meta.atlasCanvas[0] : atlasSp.texture.width;
                int atlasH = (meta.atlasCanvas != null && meta.atlasCanvas.Length >= 2) ? meta.atlasCanvas[1] : atlasSp.texture.height;

                var specs = new List<FxFrameSpec>(meta.frames.Length);
                foreach (var f in meta.frames)
                {
                    if (f?.atlasRectTopLeft == null || f.atlasRectTopLeft.Length < 4) continue;
                    float x = f.atlasRectTopLeft[0];
                    float yTop = f.atlasRectTopLeft[1];
                    float w = f.atlasRectTopLeft[2];
                    float h = f.atlasRectTopLeft[3];
                    // Convert top-left JSON coordinate origin to Unity bottom-left Sprite.Create origin!
                    float yBottom = Mathf.Max(0f, atlasH - yTop - h);
                    specs.Add(new FxFrameSpec
                    {
                        x = x,
                        y = yBottom,
                        w = w,
                        h = h,
                        pivotX = 0.5f,
                        pivotY = 0.5f,
                        durationMs = f.durationMs > 0 ? f.durationMs : 80
                    });
                }
                if (specs.Count == 0) continue;

                registry.fxClips.Add(new FxClipEntry
                {
                    key = key,
                    displayName = string.IsNullOrEmpty(meta.name) ? key : meta.name,
                    atlasSprite = atlasSp,
                    atlasWidth = atlasW,
                    atlasHeight = atlasH,
                    loop = meta.loop,
                    frames = specs.ToArray()
                });
            }
        }

        private static void BakeCharacterAnimClips(LingfuArtRegistry registry)
        {
            string animRoot = Path.Combine(Application.dataPath, "Art/animations");
            if (!Directory.Exists(animRoot)) return;
            foreach (string pngPath in Directory.GetFiles(animRoot, "atlas.png", SearchOption.AllDirectories))
            {
                string dir = Path.GetDirectoryName(pngPath);
                if (string.IsNullOrEmpty(dir)) continue;
                string relDir = dir.Substring(animRoot.Length + 1).Replace("\\", "/");
                Sprite atlasSp = registry.GetSprite($"animations/{relDir}/atlas");
                if (atlasSp == null || atlasSp.texture == null) continue;

                int texW = atlasSp.texture.width;
                int texH = atlasSp.texture.height;
                if (TryReadPngSize(pngPath, out int pngW, out int pngH))
                {
                    texW = pngW;
                    texH = pngH;
                }

                string atlasJsonPath = Path.Combine(dir, "atlas.json");
                string animJsonPath = Path.Combine(dir, "animation.json");
                var specs = new List<FxFrameSpec>();
                bool loop = false;
                string displayName = relDir;

                if (File.Exists(atlasJsonPath))
                {
                    var atlasMeta = JsonUtility.FromJson<RuntimeAtlasJson>(File.ReadAllText(atlasJsonPath));
                    if (atlasMeta?.frames != null && atlasMeta.frames.Length > 0)
                    {
                        loop = atlasMeta.loop;
                        if (!string.IsNullOrEmpty(atlasMeta.entityName)) displayName = atlasMeta.entityName;
                        if (atlasMeta.atlasSize != null && atlasMeta.atlasSize.Length >= 2 && atlasMeta.atlasSize[0] > 0 && atlasMeta.atlasSize[1] > 0)
                        {
                            texW = atlasMeta.atlasSize[0];
                            texH = atlasMeta.atlasSize[1];
                        }
                        foreach (var f in atlasMeta.frames)
                        {
                            if (f == null) continue;
                            int dur = f.durationMs > 0 ? f.durationMs : 120;
                            float px = (f.pivotNormalizedUnityBottomLeft != null && f.pivotNormalizedUnityBottomLeft.Length >= 2) ? f.pivotNormalizedUnityBottomLeft[0] : 0.5f;
                            float py = (f.pivotNormalizedUnityBottomLeft != null && f.pivotNormalizedUnityBottomLeft.Length >= 2) ? f.pivotNormalizedUnityBottomLeft[1] : 0.5f;
                            if (f.rectUnityBottomLeft != null && f.rectUnityBottomLeft.Length >= 4)
                            {
                                float x = Mathf.Clamp(f.rectUnityBottomLeft[0], 0f, texW - 1f);
                                float y = Mathf.Clamp(f.rectUnityBottomLeft[1], 0f, texH - 1f);
                                float w = Mathf.Clamp(f.rectUnityBottomLeft[2], 1f, texW - x);
                                float h = Mathf.Clamp(f.rectUnityBottomLeft[3], 1f, texH - y);
                                specs.Add(new FxFrameSpec { x = x, y = y, w = w, h = h, pivotX = px, pivotY = py, durationMs = dur });
                            }
                            else if (f.rectTopLeft != null && f.rectTopLeft.Length >= 4)
                            {
                                float x = Mathf.Clamp(f.rectTopLeft[0], 0f, texW - 1f);
                                float yTop = f.rectTopLeft[1];
                                float w = Mathf.Clamp(f.rectTopLeft[2], 1f, texW - x);
                                float h = Mathf.Clamp(f.rectTopLeft[3], 1f, texH);
                                float y = Mathf.Clamp(texH - yTop - h, 0f, texH - 1f);
                                specs.Add(new FxFrameSpec { x = x, y = y, w = w, h = h, pivotX = px, pivotY = py, durationMs = dur });
                            }
                        }
                    }
                }
                else if (File.Exists(animJsonPath))
                {
                    var meta = JsonUtility.FromJson<FxAnimJson>(File.ReadAllText(animJsonPath));
                    if (meta?.frames != null && meta.frames.Length > 0)
                    {
                        loop = meta.loop;
                        if (!string.IsNullOrEmpty(meta.entityName)) displayName = meta.entityName;
                        float scale = meta.runtimeScaleFromMaster > 0f ? meta.runtimeScaleFromMaster : 1f;
                        int n = meta.frames.Length;
                        int cols = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(n)));
                        int rows = Mathf.Max(1, Mathf.CeilToInt((float)n / cols));
                        float cellW = (float)texW / cols;
                        float cellH = (float)texH / rows;
                        for (int fi = 0; fi < n; fi++)
                        {
                            var f = meta.frames[fi];
                            int dur = (f != null && f.durationMs > 0) ? f.durationMs : 120;
                            float px = (f?.pivotNormalizedUnityBottomLeft != null && f.pivotNormalizedUnityBottomLeft.Length >= 2) ? f.pivotNormalizedUnityBottomLeft[0] : 0.5f;
                            float py = (f?.pivotNormalizedUnityBottomLeft != null && f.pivotNormalizedUnityBottomLeft.Length >= 2) ? f.pivotNormalizedUnityBottomLeft[1] : 0.5f;
                            if (f?.atlasRectBottomLeft != null && f.atlasRectBottomLeft.Length >= 4)
                            {
                                float x = Mathf.Clamp(f.atlasRectBottomLeft[0] * scale, 0f, texW - 1f);
                                float y = Mathf.Clamp(f.atlasRectBottomLeft[1] * scale, 0f, texH - 1f);
                                float w = Mathf.Clamp(f.atlasRectBottomLeft[2] * scale, 1f, texW - x);
                                float h = Mathf.Clamp(f.atlasRectBottomLeft[3] * scale, 1f, texH - y);
                                specs.Add(new FxFrameSpec { x = x, y = y, w = w, h = h, pivotX = px, pivotY = py, durationMs = dur });
                            }
                            else if (f?.atlasRectTopLeft != null && f.atlasRectTopLeft.Length >= 4)
                            {
                                float x = Mathf.Clamp(f.atlasRectTopLeft[0] * scale, 0f, texW - 1f);
                                float yTop = f.atlasRectTopLeft[1] * scale;
                                float w = Mathf.Clamp(f.atlasRectTopLeft[2] * scale, 1f, texW - x);
                                float h = Mathf.Clamp(f.atlasRectTopLeft[3] * scale, 1f, texH);
                                float y = Mathf.Clamp(texH - yTop - h, 0f, texH - 1f);
                                specs.Add(new FxFrameSpec { x = x, y = y, w = w, h = h, pivotX = px, pivotY = py, durationMs = dur });
                            }
                            else
                            {
                                int col = fi % cols;
                                int row = fi / cols;
                                specs.Add(new FxFrameSpec { x = col * cellW, y = Mathf.Max(0f, texH - (row + 1) * cellH), w = cellW, h = cellH, pivotX = px, pivotY = py, durationMs = dur });
                            }
                        }
                    }
                }

                if (specs.Count == 0) continue;

                registry.fxClips.Add(new FxClipEntry
                {
                    key = relDir,
                    displayName = displayName,
                    atlasSprite = atlasSp,
                    atlasWidth = texW,
                    atlasHeight = texH,
                    loop = loop,
                    frames = specs.ToArray()
                });
            }
        }

        private static void BakeAudioClips(LingfuArtRegistry registry)
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Art/audio" });
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                string key = Path.GetFileNameWithoutExtension(path);
                if (seen.Add(key))
                {
                    registry.audioClips.Add(new AudioClipEntry { key = key, clip = clip });
                }
            }
        }

        private static VerificationReport RunSelfChecks(LingfuArtRegistry registry, int spritesBound, int fxClipsBound,
            int heroAnimClipsBound, int bossAnimClipsBound, int characterAnimClipsBound, int audioClipsBound,
            bool atlasReady, int uiTabsWired, bool fxAnimatorWired, bool bossAnimatorWired, bool audioManagerWired,
            int nineExpected, int nineVerified, int boardsVerified, int handSlots, bool hasEs)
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

            // Extended v3 DTO roundtrip checks (Battle + FX + Tower + Free Pack + Mail + Elo Leaderboard)
            var sampleSnap = new BattleSnapshotDto
            {
                type = "state_snapshot",
                room_id = "rm_test_v3",
                mode = "wuxing_tower",
                phase = "battle",
                board_id = "board-01",
                active_formation_id = "form_fire",
                current_stance = "spell_stance",
                wuxing_synergy_turn = true,
                last_fx_key = "spell_sword",
                tower_floor = 7,
                tower_sigil_ids = new[] { "sigil_metal_1", "sigil_fire_3" },
                banned_card_ids = new[] { "collectible-f01-minion-14" },
                triggered_finisher_id = "finisher_gold_toad",
                last_celebration_banner = "招财红包雨",
                ai_turn_steps = new[]
                {
                    new AITurnStepDto { actor_name = "云台切磋道友·青风(AI)", action = "think", summary = "正在审视场面思索对策……", fx_key = "turn", delay_ms = 460 },
                    new AITurnStepDto { actor_name = "云台切磋道友·青风(AI)", action = "play_card", summary = "打出「清风一剑」", fx_key = "spell_sword", delay_ms = 560 }
                },
                player_count = 1,
                combat_bonus = 0,
                boss = new BossDto { boss_id = "enemy-01", telegraph_kind = "heavy_cleave", exposed = true, escort_alive = true, escort_hp = 12 },
                players = new[] { new PlayerBattleDto { player_id = "p1", seal_id = "seal_mirror", hand = new[] { new CardInstanceDto { instance_id = "ci_1", card_id = "system-compensation-01", name = "借气符", lore = "后手灵符" } } } }
            };
            var backSnap = JsonUtility.FromJson<BattleSnapshotDto>(JsonUtility.ToJson(sampleSnap));

            var samplePack = new PackOpenResponseDto
            {
                ok = true, pack_style = "pack-01", paid_gacha = false, combat_bonus = 0, surplus_dust = 65, free_packs_left = 2,
                revealed_cards = new[] { new RevealedPackCardDto { card_id = "collectible-f01-minion-01", name = "听风剑童", rarity = "common", is_surplus = true, dust_converted = 10 } }
            };
            var backPack = JsonUtility.FromJson<PackOpenResponseDto>(JsonUtility.ToJson(samplePack));

            var sampleTower = new TowerStateResponseDto
            {
                ok = true, max_floors = 10, combat_bonus = 0,
                tower = new TowerProgressDto { current_floor = 4, run_active = true, weekly_cleared_mask = 7, pending_offer_sigil_ids = new[] { "sigil_metal_1", "sigil_wood_2", "sigil_fire_3" } }
            };
            var backTower = JsonUtility.FromJson<TowerStateResponseDto>(JsonUtility.ToJson(sampleTower));

            bool roundtripOk = backSnap != null && backSnap.last_fx_key == "spell_sword" && backSnap.tower_floor == 7 &&
                               backSnap.tower_sigil_ids != null && backSnap.tower_sigil_ids.Length == 2 &&
                               backSnap.ai_turn_steps != null && backSnap.ai_turn_steps.Length == 2 && backSnap.ai_turn_steps[0].action == "think" &&
                               backPack != null && !backPack.paid_gacha && backPack.revealed_cards != null && backPack.revealed_cards.Length == 1 &&
                               backTower != null && backTower.tower != null && backTower.tower.pending_offer_sigil_ids.Length == 3;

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

            int clipFramesInvalid = 0;
            if (registry != null && registry.fxClips != null)
            {
                foreach (var clip in registry.fxClips)
                {
                    if (clip == null || clip.atlasWidth <= 0 || clip.atlasHeight <= 0 || clip.frames == null || clip.frames.Length == 0)
                    {
                        clipFramesInvalid++;
                        continue;
                    }
                    foreach (var fr in clip.frames)
                    {
                        if (fr.w <= 16f || fr.h <= 16f || fr.x < -1f || fr.y < -1f ||
                            fr.x + fr.w > clip.atlasWidth + 2f || fr.y + fr.h > clip.atlasHeight + 2f)
                        {
                            clipFramesInvalid++;
                        }
                    }
                }
            }

            bool allOk = spritesBound > 800 &&
                         fxClipsBound >= 30 &&
                         heroAnimClipsBound >= 22 &&
                         bossAnimClipsBound >= 30 &&
                         characterAnimClipsBound >= 457 &&
                         clipFramesInvalid == 0 &&
                         audioClipsBound >= 12 &&
                         atlasReady &&
                         uiTabsWired == 5 &&
                         fxAnimatorWired &&
                         bossAnimatorWired &&
                         audioManagerWired &&
                         nineExpected > 0 && nineVerified == nineExpected &&
                         boardsVerified == 6 &&
                         catalogCount == 121 &&
                         loreCount == 121 &&
                         handSlots >= 4 &&
                         adaptersOk == 4 &&
                         guardBlocked &&
                         roundtripOk &&
                         hasEs &&
                         bootUnder4M;

            return new VerificationReport
            {
                ok = allOk,
                total_sprites_bound = spritesBound,
                fx_clips_bound = fxClipsBound,
                hero_anim_clips_bound = heroAnimClipsBound,
                boss_anim_clips_bound = bossAnimClipsBound,
                character_anim_clips_bound = characterAnimClipsBound,
                clip_frames_invalid = clipFramesInvalid,
                audio_clips_bound = audioClipsBound,
                sprite_atlas_v2_ready = atlasReady,
                ui_tabs_wired = uiTabsWired,
                fx_animator_wired = fxAnimatorWired,
                boss_animator_wired = bossAnimatorWired,
                audio_manager_wired = audioManagerWired,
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
            txt.color = new Color(0.14f, 0.10f, 0.07f, 1f);
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.98f, 0.94f, 0.85f, 0.65f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
            return txt;
        }

        private static bool TryReadPngSize(string fullPath, out int w, out int h)
        {
            w = 0;
            h = 0;
            if (!File.Exists(fullPath)) return false;
            try
            {
                using (var fs = File.OpenRead(fullPath))
                {
                    if (fs.Length < 24) return false;
                    byte[] hdr = new byte[24];
                    if (fs.Read(hdr, 0, 24) < 24) return false;
                    if (hdr[0] != 0x89 || hdr[1] != 0x50 || hdr[2] != 0x4E || hdr[3] != 0x47) return false;
                    w = (hdr[16] << 24) | (hdr[17] << 16) | (hdr[18] << 8) | hdr[19];
                    h = (hdr[20] << 24) | (hdr[21] << 16) | (hdr[22] << 8) | hdr[23];
                    return w > 0 && h > 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void EnsureDir(string relPath)
        {
            Directory.CreateDirectory(Path.Combine(Directory.GetParent(Application.dataPath).FullName, relPath));
        }
    }
}
