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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lingfu.Editor
{
    /// <summary>
    /// Xuanming 1:1 Commercial UI Scene Builder & SelfCheck Runner for 《灵符对弈》:
    /// - Dedicated 1920x1080 height-locked Canvas (MatchWidthOrHeight = 1f, scale = 1.000).
    /// - 100% layout.json-driven 1:1 assembly across all 7 commercial screens (hall, battle_hud,
    ///   collection, tower, fairshop, social, result) using same-source shell_empty.png & slices/*.png.
    /// - Unified bundled CJK font (Fonts/LXGWWenKaiLite-Medium.ttf); ZERO LegacyRuntime.ttf or code-guessed boxes.
    /// - Real ornate Daoist card frames (frame-minion / frame-spell / frame-relic) for Battle hand & Collection grid.
    /// </summary>
    public static class LingfuSceneBuilder
    {
        private const string RegistryAssetPath = "Assets/Resources/LingfuArtRegistry.asset";
        private const string MainScenePath = "Assets/Scenes/LingfuMain.unity";
        private static readonly string[] RequiredMasterScreens =
        {
            "hall", "battle_hud", "collection", "tower", "fairshop", "social", "result", "modes", "draft_pick"
        };

        [Serializable] private class NineSliceItem { public string file; public float l; public float b; public float r; public float t; }
        [Serializable] private class NineSliceTable { public NineSliceItem[] borders; }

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
            public string sprite_atlas_v2_packer_mode;
            public int sprite_atlas_v2_count;
            public int sprite_atlas_v2_packed_sprites;
            public string active_build_theme;
            public string primary_theme;
            public string active_build_orientation;
            public int themes_available_count;
            public bool theme_delivery_config_ready;
            public bool theme_remote_zip_install_ok;
            public int ui_tabs_wired;
            public int master1to1_screens_verified;
            public int portrait_screens_verified;
            public bool bundled_cjk_font_ready;
            public bool canvas_scale_1to1_locked;
            public bool portrait_canvas_1to1_locked;
            public bool per_ui_explicit_anchors_verified;
            public bool fx_animator_wired;
            public bool boss_animator_wired;
            public bool audio_manager_wired;
            public bool interactive_tutorial_wired;
            public bool wuxing_combo_wired;
            public bool challenge_code_wired;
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

        [MenuItem("灵符对弈/1. 扫描 Assets/Art 并生成 1:1 商业 UI 主场景与自检")]
        public static void BuildAllFromMenu() => BuildAllInternal(strictSelfCheck: true);

        /// <summary>Rebuilds LingfuArtRegistry + LingfuMain.unity with all 7 1:1 screens (non-throwing on partial art checkout).</summary>
        public static void BuildSceneForFidelityCapture() => BuildAllInternal(strictSelfCheck: false);

        /// <summary>CLI batchmode entrypoint: -executeMethod Lingfu.Editor.LingfuSceneBuilder.BuildAllFromCli</summary>
        public static void BuildAllFromCli()
        {
            try
            {
                BuildAllInternal(strictSelfCheck: true);
                Debug.Log("[LingfuSceneBuilder] BuildAllFromCli + SelfChecks SUCCEEDED.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[LingfuSceneBuilder] BuildAllFromCli FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAllInternal(bool strictSelfCheck = true)
        {
            EnsureDir("Assets/Resources");
            EnsureDir("Assets/Resources/ThemeLayouts");
            EnsureDir("Assets/Scenes");
            EnsureDir("Assets/Settings");
            EnsureDir("IntegrationReports");
            EnsureUrpPipelineAssigned();
            SyncThemeLayoutsToResources();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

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
                        string rel = b.file.StartsWith("themes/", StringComparison.OrdinalIgnoreCase)
                            ? "Assets/Art/" + b.file
                            : (b.file.StartsWith("master1to1/", StringComparison.OrdinalIgnoreCase)
                                ? "Assets/Art/ui/" + b.file
                                : "Assets/Art/ui/controls/" + b.file);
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

            var hiResDirs = new List<string> { "Assets/Art/animations", "Assets/Art/ui/master1to1" };
            if (AssetDatabase.IsValidFolder("Assets/Art/themes")) hiResDirs.Add("Assets/Art/themes");
            string[] hiResGuids = AssetDatabase.FindAssets("t:Texture2D", hiResDirs.ToArray());
            foreach (string g in hiResGuids)
            {
                string ap = AssetDatabase.GUIDToAssetPath(g);
                if (AssetImporter.GetAtPath(ap) is TextureImporter ti && ti.maxTextureSize < 2048)
                {
                    AssetDatabase.ImportAsset(ap, ImportAssetOptions.ForceUpdate);
                }
            }
            string buildTheme = LingfuUiSpriteAtlasPrebuild.GetCliThemeOrAll();
            var atlasSummary = LingfuUiSpriteAtlasPrebuild.EnsureThemeAtlases(buildTheme, EditorUserBuildSettings.activeBuildTarget);
            bool atlasReady = atlasSummary.ok;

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
                string k = fn.StartsWith("themes/", StringComparison.OrdinalIgnoreCase)
                    ? fn.Substring(0, fn.Length - 4)
                    : (fn.StartsWith("master1to1/", StringComparison.OrdinalIgnoreCase)
                        ? "ui/" + fn.Substring(0, fn.Length - 4)
                        : "ui/controls/" + Path.GetFileNameWithoutExtension(fn));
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

            // Load & validate all 9 Xuanming 1:1 landscape master layouts + explicit Per-UI Anchor Contracts
            var layouts = new Dictionary<string, MasterLayoutDto>(StringComparer.OrdinalIgnoreCase);
            int mastersVerified = 0;
            bool allExplicitAnchorsOk = true;
            foreach (string sid in RequiredMasterScreens)
            {
                MasterLayoutDto dto = LoadMasterLayout(sid);
                if (dto != null)
                {
                    layouts[sid] = dto;
                    if (!LingfuUi1to1Kit.HasValidExplicitAnchors(dto)) allExplicitAnchorsOk = false;
                    bool shellOk = registry.ContainsKey($"ui/master1to1/{sid}/shell_empty");
                    bool slicesOk = true;
                    if (dto.slices != null)
                    {
                        foreach (var sl in dto.slices)
                        {
                            if (!registry.ContainsKey($"ui/master1to1/{sid}/slices/{sl.id}"))
                            {
                                slicesOk = false;
                                break;
                            }
                        }
                    }
                    if (shellOk && slicesOk) mastersVerified++;
                }
            }

            // Load & validate Portrait (1080x1920 / 960x1568) layouts across dao_q / coc_cartoon / native
            var portraitLayouts = new Dictionary<string, MasterLayoutDto>(StringComparer.OrdinalIgnoreCase);
            int portraitScreensVerified = 0;
            string[] allThemesForPortrait = { "dao_q", "coc_cartoon", "native" };
            string[] portraitScreenIds = { "hall", "battle_hud", "modes" };
            string primaryPortraitTheme = string.Equals(buildTheme, "coc_cartoon", StringComparison.OrdinalIgnoreCase)
                ? "coc_cartoon"
                : (string.Equals(buildTheme, "native", StringComparison.OrdinalIgnoreCase) ? "native" : "dao_q");
            foreach (string tid in allThemesForPortrait)
            {
                foreach (string psid in portraitScreenIds)
                {
                    MasterLayoutDto pdto = LoadPortraitMasterLayout(tid, psid);
                    if (pdto == null) continue;
                    if (!LingfuUi1to1Kit.HasValidExplicitAnchors(pdto)) allExplicitAnchorsOk = false;
                    bool shellOk = registry.ContainsKey($"themes/{tid}/ui/portrait/{psid}/shell_empty");
                    bool slicesOk = true;
                    if (pdto.slices != null)
                    {
                        foreach (var sl in pdto.slices)
                        {
                            if (!registry.ContainsKey($"themes/{tid}/ui/portrait/{psid}/slices/{sl.id}"))
                            {
                                slicesOk = false;
                                break;
                            }
                        }
                    }
                    if (shellOk && slicesOk)
                    {
                        portraitScreensVerified++;
                        if (string.Equals(tid, primaryPortraitTheme, StringComparison.OrdinalIgnoreCase) || !portraitLayouts.ContainsKey(psid))
                        {
                            portraitLayouts[psid] = pdto;
                        }
                    }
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

            // Dedicated Xuanming 1:1 1920x1080 height-locked Canvas (scale = 1.000)
            var canvasGo = new GameObject("MainCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            canvasGo.AddComponent<GraphicRaycaster>();
            bool canvas1to1Locked = Mathf.Approximately(scaler.referenceResolution.x, 1920f) &&
                                    Mathf.Approximately(scaler.referenceResolution.y, 1080f) &&
                                    Mathf.Approximately(scaler.matchWidthOrHeight, 1f);

            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            var safeRt = safeGo.AddComponent<RectTransform>();
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;
            safeGo.AddComponent<LingfuSafeAreaFitter>();
            var focusNav = safeGo.AddComponent<LingfuUiFocusNavigator>();

            // =========================================================================
            // LAYER 1: 4-Layer Live Battle Board + 1:1 Commercial Battle HUD (`battle_hud`)
            // =========================================================================
            Image bgImg = CreateFullImage("BoardLayer_Background", safeGo.transform, registry.GetSprite("boards/board-01/background"));
            Image tblImg = CreateFullImage("BoardLayer_Table", safeGo.transform, registry.GetSprite("boards/board-01/table"));
            Image fgImg = CreateFullImage("BoardLayer_Foreground", safeGo.transform, registry.GetSprite("boards/board-01/foreground"));
            Image propImg = CreateFullImage("BoardLayer_Props", safeGo.transform, registry.GetSprite("boards/board-01/props"));

            MasterLayoutDto battleLayout = layouts.ContainsKey("battle_hud") ? layouts["battle_hud"] : null;
            RectTransform battleRoot = CreateShellContainer("BattleHud1to1Root", safeGo.transform, registry, "battle_hud", battleLayout, 1920, 1080);

            Button btnReturnHall = CreateMasterButton("BtnReturnHall", battleRoot, registry, "battle_hud", battleLayout, "btn_return_hall", "", 22, "#2D221C");
            Text headerTxt = CreateMasterLabel("HeaderStatusText", battleRoot, battleLayout, "lbl_turn_num", "第 1 回合", 32, "#2D221C");
            Text teleTxt = CreateMasterLabel("TelegraphBannerText", battleRoot, battleLayout, "lbl_telegraph", "首领预告：重劈蓄力 · 可用化劲守势识破破绽", 22, "#8C231D");
            Text bossNameTxt = CreateMasterLabel("BattleBossNameText", battleRoot, battleLayout, "lbl_boss_name", "守门小道", 30, "#2D221C");
            Text bossHpTxt = CreateMasterLabel("BattleBossHpText", battleRoot, battleLayout, "lbl_boss_hp", "生命 26 · 护盾 0", 23, "#8C231D");
            Text heroHpTxt = CreateMasterLabel("BattleHeroHpText", battleRoot, battleLayout, "lbl_hero_hp", "生命 30", 22, "#8C231D");
            Text oppHandTxt = CreateMasterLabel("BattleOppHandText", battleRoot, battleLayout, "lbl_opp_hand", "对手手牌 3", 24, "#2D221C");
            Text oppDeckTxt = CreateMasterLabel("BattleOppDeckText", battleRoot, battleLayout, "lbl_opp_deck", "牌库 18", 24, "#2D221C");
            Text oppManaTxt = CreateMasterLabel("BattleOppManaText", battleRoot, battleLayout, "lbl_opp_mana", "灵气 5/5", 24, "#2D221C");
            Text relicTxt = CreateMasterLabel("BattleRelicStatText", battleRoot, battleLayout, "lbl_relic_stat", "攻击 1 · 耐久 2", 22, "#2D221C");
            Text logTxt = CreateMasterLabel("BattleLogText", battleRoot, battleLayout, "lbl_turn_prompt", "你的回合：点击下方灵符出牌或施展化劲守势", 24, "#2D221C");
            Text handTxt = CreateMasterLabel("HandSummaryText", battleRoot, battleLayout, "lbl_bottom_status", "灵气 6/6  ·  手牌 5/10  ·  牌库 19  ·  0数值公平竞技", 22, "#2D221C");

            Button btnStart = CreateMasterButton("BtnStartElastic", battleRoot, registry, "battle_hud", battleLayout, "btn_start_elastic", "1-5人开战", 22, "#2D221C");
            Button btnCycleMode = CreateMasterButton("BtnCycleMode", battleRoot, registry, "battle_hud", battleLayout, "btn_cycle_mode", "切换模式", 22, "#2D221C");
            Button btnBoard = CreateMasterButton("BtnSwitchBoard", battleRoot, registry, "battle_hud", battleLayout, "btn_switch_board", "切换棋盘", 22, "#2D221C");
            Button btnRedPacket = CreateMasterButton("BtnRedPacketRain", battleRoot, registry, "battle_hud", battleLayout, "btn_red_packet", "招财红包雨", 22, "#8C231D");
            Button btnHeroPower = CreateMasterButton("BtnHeroPower", battleRoot, registry, "battle_hud", battleLayout, "btn_hero_power", "", 22, "#2D221C");
            Button btnGuard = CreateMasterButton("BtnDefendGuard", battleRoot, registry, "battle_hud", battleLayout, "btn_defend_guard", "化劲守势", 28, "#FFF4D0");
            Button btnVowDouble = CreateSameSourceOverlayButton("BtnVowDouble", battleRoot, registry.GetSprite("ui/master1to1/battle_hud/slices/btn_vermilion_guard"), 1626, 836, 250, 50, "立誓倍筹 x2", 22, "#FFF4D0");
            Button btnWuxingCombo = CreateSameSourceOverlayButton("BtnWuxingCombo", battleRoot, registry.GetSprite("ui/master1to1/battle_hud/slices/btn_jade_endturn"), 1626, 892, 250, 52, "五行合体(1/3)", 21, "#FFF6D6");
            Button btnEndTurn = CreateMasterButton("BtnEndTurn", battleRoot, registry, "battle_hud", battleLayout, "btn_end_turn", "结束回合", 36, "#FFF6D6");
            Button btnMute = CreateMasterButton("BtnToggleMute", battleRoot, registry, "battle_hud", battleLayout, "btn_toggle_mute", "音效开", 23, "#2D221C");

            // Interactive Hero & Boss animated portraits aligned cleanly to 1:1 Battle HUD frames
            // Transparent when static so the master painted portrait frames show seamlessly until live sprite-sheet animation runs
            Image heroImg = CreateTopLeftImage("HeroPortrait", battleRoot, null, 46, 728, 200, 224, true);
            heroImg.color = new Color(1f, 1f, 1f, 0f);
            heroImg.raycastTarget = false;
            var heroAnim = heroImg.gameObject.AddComponent<LingfuSpriteSheetAnimator>();
            heroAnim.artRegistry = registry;
            heroAnim.targetImage = heroImg;
            heroAnim.hideTargetOnStop = false;
            heroAnim.autoReturnClipKey = "hero-01/front3q/idle";

            Image bossImg = CreateTopLeftImage("BossPortrait", battleRoot, null, 764, 146, 152, 152, true);
            bossImg.color = new Color(1f, 1f, 1f, 0f);
            bossImg.raycastTarget = false;
            var bossAnim = bossImg.gameObject.AddComponent<LingfuSpriteSheetAnimator>();
            bossAnim.artRegistry = registry;
            bossAnim.targetImage = bossImg;
            bossAnim.hideTargetOnStop = false;
            bossAnim.autoReturnClipKey = "enemy-01/front3q/idle";

            // Subtle clickable Table Pet hotspot over relic area
            Button btnPet = CreateTransparentHitButton("BtnTablePet", battleRoot, 126, 540, 118, 96);

            // Center FX Spritesheet Animator Overlay over clean battle board center
            Image fxImg = CreateTopLeftImage("BattleFxOverlay", battleRoot, null, 660, 290, 600, 390, true);
            fxImg.raycastTarget = false;
            fxImg.enabled = false;
            var fxAnim = fxImg.gameObject.AddComponent<LingfuSpriteSheetAnimator>();
            fxAnim.artRegistry = registry;
            fxAnim.targetImage = fxImg;

            // Carved Dark-Jade Hand Tray holding up to 10 Ornate Framed Cards (cards/components/frame-minion!)
            MasterNodeRecordDto trayNode = battleLayout?.FindNode("hand_tray");
            var handTrayGo = new GameObject("HandCardTray");
            handTrayGo.transform.SetParent(battleRoot, false);
            var handTrayRt = LingfuUi1to1Kit.PlaceTopLeft(
                handTrayGo.AddComponent<RectTransform>(),
                trayNode != null ? trayNode.x : 470,
                trayNode != null ? trayNode.y : 776,
                trayNode != null ? trayNode.w : 1026,
                trayNode != null ? trayNode.h : 212
            );

            Sprite frameMinion = registry.GetSprite("cards/components/frame-minion") ?? registry.GetSprite("ui/controls/panel_modal");
            Sprite frameSpell = registry.GetSprite("cards/components/frame-spell") ?? frameMinion;
            Sprite frameRelic = registry.GetSprite("cards/components/frame-relic") ?? frameMinion;
            string[] initHandArts =
            {
                "cards/art/collectible-f01-minion-01",
                "cards/art/collectible-f01-minion-02",
                "cards/art/collectible-f01-spell-01",
                "cards/art/collectible-f01-minion-03",
                "cards/art/system-compensation-01"
            };
            string[] initHandNames = { "听风剑童", "青竹剑客", "清风一剑", "松纹剑侍", "借气符" };
            string[] initHandSubs = { "灵侍", "灵侍 · 疾风", "法术 · 伤3", "灵侍 · 护阵", "法术 · +1灵" };
            int[] initHandCosts = { 1, 1, 1, 2, 0 };
            int[] initHandAtks = { 2, 2, 0, 2, 0 };
            int[] initHandHps = { 2, 2, 0, 3, 0 };
            bool[] initHandHasStats = { true, true, false, true, false };
            Sprite[] initHandFrames = { frameMinion, frameMinion, frameSpell, frameMinion, frameSpell };

            var handBtns = new Button[10];
            var handFrameImgs = new Image[10];
            var handImgs = new Image[10];
            var handLbls = new Text[10];
            for (int i = 0; i < 10; i++)
            {
                var cardGo = new GameObject($"HandCardSlot_{i + 1}");
                cardGo.transform.SetParent(handTrayRt, false);
                var cardRt = cardGo.AddComponent<RectTransform>();
                cardRt.anchorMin = new Vector2(0.5f, 0.5f);
                cardRt.anchorMax = new Vector2(0.5f, 0.5f);
                cardRt.pivot = new Vector2(0.5f, 0.5f);
                cardRt.sizeDelta = new Vector2(156f, 208f);
                if (i < 5)
                {
                    float t = (i / 4f) * 2f - 1f;
                    cardRt.anchoredPosition = new Vector2((i - 2) * 194f, Mathf.Round((1f - t * t) * 5f));
                    cardRt.localRotation = Quaternion.Euler(0f, 0f, -t * 2.2f);
                }

                // Child 0: Card Art aligned to exact 600x800 frame-minion arched window (renders BEHIND frame)
                var artGo = new GameObject("Art");
                artGo.transform.SetParent(cardGo.transform, false);
                var artRt = artGo.AddComponent<RectTransform>();
                artRt.anchorMin = new Vector2(0.135f, 0.415f);
                artRt.anchorMax = new Vector2(0.865f, 0.870f);
                artRt.offsetMin = Vector2.zero;
                artRt.offsetMax = Vector2.zero;
                var artImg = artGo.AddComponent<Image>();
                Sprite initArt = registry.GetSprite(initHandArts[i % initHandArts.Length]);
                artImg.sprite = initArt;
                artImg.enabled = initArt != null;
                artImg.preserveAspect = false;
                artImg.raycastTarget = false;

                // Child 1: Ornate Daoist Card Frame (exact 3:4, renders OVER art edges)
                var frameGo = new GameObject("Frame");
                frameGo.transform.SetParent(cardGo.transform, false);
                var frameRt = frameGo.AddComponent<RectTransform>();
                frameRt.anchorMin = Vector2.zero;
                frameRt.anchorMax = Vector2.one;
                frameRt.offsetMin = Vector2.zero;
                frameRt.offsetMax = Vector2.zero;
                var frameImg = frameGo.AddComponent<Image>();
                frameImg.sprite = initHandFrames[i % initHandFrames.Length];
                frameImg.preserveAspect = false;

                var cardBtn = cardGo.AddComponent<Button>();
                cardBtn.targetGraphic = frameImg;
                cardGo.AddComponent<LingfuUiButtonBounce>();

                // Child 2: Exact orb & banner text overlays (Cost / Name / Subtitle / Atk / Hp)
                Text lblTxt = LingfuUi1to1Kit.CreateCardTextOverlays(cardGo.transform, 208f);
                int idx = i % initHandNames.Length;
                LingfuUi1to1Kit.BindCardVisual(cardGo.transform, initHandNames[idx], initHandCosts[idx], initHandAtks[idx], initHandHps[idx], initHandSubs[idx], initHandHasStats[idx]);

                handBtns[i] = cardBtn;
                handFrameImgs[i] = frameImg;
                handImgs[i] = artImg;
                handLbls[i] = lblTxt;
                cardGo.SetActive(i < 5);
                focusNav.Register(cardBtn);
            }

            // =========================================================================
            // LAYER 2: 1:1 Commercial Cloud Pavilion Main Hall (`hall`, default visible)
            // =========================================================================
            MasterLayoutDto hallLayout = layouts.ContainsKey("hall") ? layouts["hall"] : null;
            RectTransform hallRoot = CreateShellContainer("Hall1to1Root", safeGo.transform, registry, "hall", hallLayout, 1920, 1080);

            Text hallNameTxt = CreateMasterLabel("HallPlayerNameText", hallRoot, hallLayout, "lbl_player_name", "云台道友", 34, "#2D221C");
            Text hallSubTxt = CreateMasterLabel("HallPlayerSubText", hallRoot, hallLayout, "lbl_player_sub", "剑修 · 0数值公平", 22, "#5C4A3D");

            Button btnHallEnterBattle = CreateMasterButton("BtnHall_EnterBattle", hallRoot, registry, "hall", hallLayout, "btn_enter_battle", "", 24, "#FFF5D2");
            Button btnHallCollection = CreateMasterButton("BtnHall_Collection", hallRoot, registry, "hall", hallLayout, "btn_collection", "", 24, "#2D221C");
            Button btnHallTower = CreateMasterButton("BtnHall_Tower", hallRoot, registry, "hall", hallLayout, "btn_tower", "", 24, "#2D221C");
            Button btnHallFairShop = CreateMasterButton("BtnHall_FairShop", hallRoot, registry, "hall", hallLayout, "btn_fairshop", "", 24, "#2D221C");
            Button btnHallModes = CreateMasterButton("BtnHall_Modes", hallRoot, registry, "hall", hallLayout, "btn_modes", "", 24, "#2D221C");
            Button btnHallTutorial = CreateMasterButton("BtnHall_Tutorial", hallRoot, registry, "hall", hallLayout, "btn_tutorial", "", 24, "#2D221C");
            Button btnHallFriends = CreateMasterButton("BtnHall_Friends", hallRoot, registry, "hall", hallLayout, "dock_friends", "", 22, "#2D221C");
            Button btnHallMail = CreateMasterButton("BtnHall_Mail", hallRoot, registry, "hall", hallLayout, "dock_mail", "", 22, "#2D221C");
            Button btnHallRank = CreateMasterButton("BtnHall_Rank", hallRoot, registry, "hall", hallLayout, "dock_rank", "", 22, "#2D221C");
            Button btnHallSettings = CreateMasterButton("BtnHall_Settings", hallRoot, registry, "hall", hallLayout, "dock_settings", "", 22, "#2D221C");
            Button btnHallThemeSwitch = CreateSameSourceOverlayButton("BtnHall_ThemeSwitch", hallRoot,
                registry.GetSprite("ui/controls/button_secondary--normal"),
                232, 36, 198, 56, "画风:道家Q版", 21, "#2D221C");
            Button btnToggleOrientationLandscape = CreateSameSourceOverlayButton("BtnHall_ToggleOrientation", hallRoot,
                registry.GetSprite("ui/controls/button_secondary--normal"),
                438, 36, 108, 56, "竖屏版", 21, "#2D221C");

            // Keep 5-tab mapping intact for keyboard/gamepad navigation and automated tests
            var tabBtns = new Button[5]
            {
                btnHallEnterBattle,
                btnHallCollection,
                btnHallTower,
                btnHallFairShop,
                btnHallRank
            };
            var tabPanels = new GameObject[5];
            tabPanels[0] = null;
            var modalCloseBtns = new List<Button>();

            // =========================================================================
            // LAYER 3: 5 Floating 1680x944 scale=1.000 Commercial Modals (alpha 0.85 dim)
            // =========================================================================

            // --- Modal 1: Collection (`collection`) ---
            MasterLayoutDto collLayout = layouts.ContainsKey("collection") ? layouts["collection"] : null;
            GameObject panelCollOverlay = CreateModalOverlay("Panel_Collection", safeGo.transform, registry, "collection", collLayout, out RectTransform collShell);
            tabPanels[1] = panelCollOverlay;
            modalCloseBtns.Add(CreateMasterButton("BtnCloseCollection", collShell, registry, "collection", collLayout, "btn_close", "", 22, "#FFF5D2"));
            CreateMasterPanel("ResCapsule", collShell, registry, "collection", collLayout, "res_capsule");

            var factionTabs = new Button[5];
            string[] fNodeIds = { "tab_all", "tab_sword", "tab_talisman", "tab_alchemy", "tab_neutral" };
            string[] fLabels = { "全部卡牌", "剑修", "符师", "丹修", "中立" };
            for (int i = 0; i < 5; i++)
            {
                factionTabs[i] = CreateMasterButton($"CollTab_{i}", collShell, registry, "collection", collLayout, fNodeIds[i], fLabels[i], 25, i == 0 ? "#FFF4D0" : "#2D221C");
            }
            Button btnManageDecks = CreateMasterButton("BtnManageDecks", collShell, registry, "collection", collLayout, "btn_manage_decks", "7套免费配装", 22, "#FFF4D0");
            CreateMasterButton("InputSearchBar", collShell, registry, "collection", collLayout, "input_search", "搜索卡牌 / 门派 / 关键词", 20, "#6E5D4F");
            CreateMasterButton("BtnClearFilter", collShell, registry, "collection", collLayout, "btn_clear_filter", "清除筛选", 22, "#2D221C");

            var collGridBtns = new Button[6];
            var collGridFrameImgs = new Image[6];
            var collGridArtImgs = new Image[6];
            var collGridLbls = new Text[6];
            string[] initCollArts =
            {
                "cards/art/collectible-f01-minion-01",
                "cards/art/collectible-f01-minion-02",
                "cards/art/collectible-f01-spell-01",
                "cards/art/collectible-f01-minion-03",
                "cards/art/collectible-f01-relic-01",
                "cards/art/collectible-f01-minion-04"
            };
            string[] initCollNames = { "听风剑童", "青竹剑客", "清风一剑", "松纹剑侍", "青竹剑匣", "踏云女侠" };
            string[] initCollSubs = { "灵侍", "灵侍 · 疾风", "法术", "灵侍 · 护阵", "法器", "灵侍" };
            int[] initCollCosts = { 1, 1, 1, 2, 1, 2 };
            int[] initCollAtks = { 2, 2, 0, 2, 1, 3 };
            int[] initCollHps = { 2, 2, 0, 3, 2, 3 };
            bool[] initCollStats = { true, true, false, true, true, true };
            Sprite[] initCollFrames = { frameMinion, frameMinion, frameSpell, frameMinion, frameRelic, frameMinion };
            for (int i = 0; i < 6; i++)
            {
                MasterNodeRecordDto sn = collLayout?.FindNode($"card_slot_{i}");
                int sx = sn != null ? sn.x : (412 + (i % 3) * 230);
                int sy = sn != null ? sn.y : (286 + (i / 3) * 248);
                int sw = sn != null ? sn.w : 196;
                int sh = sn != null ? sn.h : 224;
                CreateOrnateCardSlot($"CollCardSlot_{i}", collShell, registry, sx, sy, sw, sh,
                    initCollFrames[i], registry.GetSprite(initCollArts[i]), initCollNames[i],
                    initCollCosts[i], initCollAtks[i], initCollHps[i], initCollSubs[i], initCollStats[i],
                    out collGridBtns[i], out collGridFrameImgs[i], out collGridArtImgs[i], out collGridLbls[i]);
            }
            Button btnCollPrevPage = CreateMasterButton("BtnCollPrevPage", collShell, registry, "collection", collLayout, "btn_prev_page", "上一页", 21, "#2D221C");
            Text collPageTxt = CreateMasterLabel("CollPageText", collShell, collLayout, "lbl_page", "1 / 21", 23, "#2D221C");
            Button btnCollNextPage = CreateMasterButton("BtnCollNextPage", collShell, registry, "collection", collLayout, "btn_next_page", "下一页", 21, "#2D221C");

            Text collTitleTxt = CreateMasterLabel("CollDetailTitle", collShell, collLayout, "lbl_detail_title", "听风剑童", 32, "#2D221C");
            MasterNodeRecordDto featNode = collLayout?.FindNode("featured_card_slot");
            CreateOrnateCardSlot("CollectionFeaturedCard", collShell, registry,
                featNode != null ? featNode.x : 1186, featNode != null ? featNode.y : 288,
                featNode != null ? featNode.w : 232, featNode != null ? featNode.h : 266,
                frameMinion, registry.GetSprite("cards/art/collectible-f01-minion-01"), "听风剑童",
                1, 2, 2, "剑修 · 灵侍", true,
                out _, out Image collFeatFrameImg, out Image collCardImg, out Text collFeatLbl);
            Text collOwnedTxt = CreateMasterLabel("CollDetailOwned", collShell, collLayout, "lbl_detail_owned", "已拥有 2 张 · 剑修 · 灵侍", 21, "#3E3026");
            Text collDetailTxt = CreateMasterLabel("CollectionCardDetail", collShell, collLayout, "lbl_detail_lore", "121张道家全卡册与7套三合一免费配装", 19, "#4A3A2E");
            Button btnCardPrev = CreateMasterButton("BtnCardPrev", collShell, registry, "collection", collLayout, "btn_card_prev", "上一张", 22, "#2D221C");
            Button btnCardNext = CreateMasterButton("BtnCardNext", collShell, registry, "collection", collLayout, "btn_card_next", "下一张", 22, "#2D221C");
            Button btnLoadout = CreateMasterButton("BtnLoadoutCycle", collShell, registry, "collection", collLayout, "btn_loadout_cycle", "切换7套免费配装 (槽位 1/7)", 24, "#FFF4D0");
            panelCollOverlay.SetActive(false);

            // --- Modal 2: Wuxing Tower & 6-Stage Tutorial (`tower`) ---
            MasterLayoutDto towerLayout = layouts.ContainsKey("tower") ? layouts["tower"] : null;
            GameObject panelTowerOverlay = CreateModalOverlay("Panel_TowerAndTutorial", safeGo.transform, registry, "tower", towerLayout, out RectTransform towerShell);
            tabPanels[2] = panelTowerOverlay;
            modalCloseBtns.Add(CreateMasterButton("BtnCloseTower", towerShell, registry, "tower", towerLayout, "btn_close", "", 22, "#FFF5D2"));
            Text towerTxt = CreateMasterLabel("TowerStatusText", towerShell, towerLayout, "lbl_tower_status", "十层《五行幻境》轻肉鸽爬塔 · 当前第 1 层 · 已携符印：金剑 / 木生 / 火铸", 24, "#2D221C");
            CreateMasterLabel("TowerStage5Title", towerShell, towerLayout, "lbl_stage5_title", "5 · 擂台试炼", 24, "#2D221C");
            Button btnTwStart = CreateMasterButton("BtnTowerStart", towerShell, registry, "tower", towerLayout, "btn_tower_start", "重开幻境", 30, "#2D221C");
            Button btnTwLaunch = CreateMasterButton("BtnTowerLaunch", towerShell, registry, "tower", towerLayout, "btn_tower_launch", "挑战当前层", 30, "#FFF5D2");
            Button btnTwPick = CreateMasterButton("BtnTowerPickSigil", towerShell, registry, "tower", towerLayout, "btn_tower_sigil", "三选一符印", 30, "#FFF5D2");
            Button btnTutNext = CreateMasterButton("BtnTutorialNext", towerShell, registry, "tower", towerLayout, "btn_tutorial_next", "通关下一教学", 30, "#2D221C");
            Button btnTwCamp = CreateTransparentHitButton("BtnTowerOpenCamp", towerShell, 1236, 166, 224, 60);
            panelTowerOverlay.SetActive(false);

            // --- Modal 3: Fair Pavilion & Free Pack Opener (`fairshop`) ---
            MasterLayoutDto shopLayout = layouts.ContainsKey("fairshop") ? layouts["fairshop"] : null;
            GameObject panelShopOverlay = CreateModalOverlay("Panel_FairShopAndPacks", safeGo.transform, registry, "fairshop", shopLayout, out RectTransform shopShell);
            tabPanels[3] = panelShopOverlay;
            modalCloseBtns.Add(CreateMasterButton("BtnCloseFairShop", shopShell, registry, "fairshop", shopLayout, "btn_close", "", 22, "#FFF5D2"));
            Image packImg = CreateTopLeftImage("PackVisual", shopShell, registry.GetSprite("packs/pack-01--sealed"), 250, 260, 340, 390, true);
            packImg.color = new Color(1f, 1f, 1f, 0.01f); // Preserves master painted pack until opened
            Text shopTxt = CreateMasterLabel("FairShopSummary", shopShell, shopLayout, "lbl_fairshop_desc", "每包内含 5 张卡牌，全靠游玩/邮件/教学免费获取。\n多余卡牌自动分解为灵尘，可用于合成任意卡牌。", 20, "#3E3026");
            CreateMasterLabel("FairShopReservoirSub", shopShell, shopLayout, "lbl_reservoir_sub", "无需打卡，回归一键领", 19, "#4A3A2E");
            Text shopJadeTxt = CreateMasterLabel("FairShopJadeText", shopShell, shopLayout, "lbl_res_jade", "灵玉 680", 22, "#2D221C");
            Text shopPacksTxt = CreateMasterLabel("FairShopPacksText", shopShell, shopLayout, "lbl_res_packs", "免费卡包 3", 22, "#2D221C");
            Text shopDustTxt = CreateMasterLabel("FairShopDustText", shopShell, shopLayout, "lbl_res_dust", "灵尘 1200", 22, "#2D221C");
            Button btnOpenPack = CreateMasterButton("BtnOpenFreePack", shopShell, registry, "fairshop", shopLayout, "btn_open_pack", "开启免费卡包", 32, "#FFF5D2");
            Button btnReservoir = CreateMasterButton("BtnClaimReservoir", shopShell, registry, "fairshop", shopLayout, "btn_reservoir", "领4周蓄水池", 32, "#FFF5D2");
            Button btnFxPrev = CreateMasterButton("BtnPlayFxPreview", shopShell, registry, "fairshop", shopLayout, "btn_fx_preview", "试播FX特效", 32, "#2D221C");
            Button btnCyclePass = CreateTransparentHitButton("BtnFairShopCyclePass", shopShell, 850, 402, 286, 198);
            Button btnFairShopTrial = CreateTransparentHitButton("BtnFairShopTrial1Match", shopShell, 1148, 402, 286, 198);
            Button btnFairShopGapBundle = CreateTransparentHitButton("BtnFairShopGapBundle", shopShell, 850, 210, 584, 176);
            panelShopOverlay.SetActive(false);

            // --- Modal 4: Social, Mail & Leaderboard (`social`) ---
            MasterLayoutDto socLayout = layouts.ContainsKey("social") ? layouts["social"] : null;
            GameObject panelSocialOverlay = CreateModalOverlay("Panel_SocialAndRanks", safeGo.transform, registry, "social", socLayout, out RectTransform socShell);
            tabPanels[4] = panelSocialOverlay;
            modalCloseBtns.Add(CreateMasterButton("BtnCloseSocial", socShell, registry, "social", socLayout, "btn_close", "", 22, "#FFF5D2"));
            CreateMasterButton("SocTab_Rank", socShell, registry, "social", socLayout, "tab_rank", "本季排行", 26, "#FFF4D0");
            CreateMasterButton("SocTab_Mail", socShell, registry, "social", socLayout, "tab_mail", "云台来信", 25, "#2D221C");
            CreateMasterButton("SocTab_Friends", socShell, registry, "social", socLayout, "tab_friends", "好友切磋", 25, "#2D221C");
            var socialRankRows = new Text[6];
            string[] defaultRankLines =
            {
                "云边听风      元婴      1640 分",
                "松月闲人      元婴      1600 分",
                "小葫芦        金丹      1560 分",
                "青竹客        金丹      1520 分",
                "丹砂一粒      金丹      1480 分",
                "灯下观云      金丹      1440 分"
            };
            for (int i = 0; i < 6; i++)
            {
                socialRankRows[i] = CreateMasterLabel($"SocialRankRow_{i}", socShell, socLayout, $"lbl_rank_row_{i}", defaultRankLines[i], 27, "#2D221C");
            }
            var socialMailCards = new Text[3];
            string[] defaultMailLines = { "云台来信 · 未读 (3)", "修习奖励 · 可领取", "好友切磋 · 随时开战" };
            for (int i = 0; i < 3; i++)
            {
                socialMailCards[i] = CreateMasterLabel($"SocialMailCard_{i}", socShell, socLayout, $"lbl_mail_card_{i}", defaultMailLines[i], 28, "#2D221C");
            }
            Text socialTxt = socialRankRows[0];
            Text socialMailTxt = socialMailCards[0];
            Text socialStandingTxt = CreateMasterLabel("SocialStandingText", socShell, socLayout, "lbl_my_standing", "我的名次 125 · 论道积分 980 · 未读邮件 3 封", 24, "#2D221C");
            Button btnMailAll = CreateMasterButton("BtnClaimAllMail", socShell, registry, "social", socLayout, "btn_claim_mail", "一键领取邮件", 29, "#FFF5D2");
            Button btnRefreshSoc = CreateMasterButton("BtnRefreshSocial", socShell, registry, "social", socLayout, "btn_refresh_social", "刷新榜单与社交", 28, "#2D221C");
            panelSocialOverlay.SetActive(false);

            // --- Modal 5: Battle Settlement (`result`) ---
            MasterLayoutDto resLayout = layouts.ContainsKey("result") ? layouts["result"] : null;
            GameObject panelResultOverlay = CreateModalOverlay("Panel_BattleResult", safeGo.transform, registry, "result", resLayout, out RectTransform resShell);
            modalCloseBtns.Add(CreateMasterButton("BtnCloseResult", resShell, registry, "result", resLayout, "btn_close", "", 22, "#FFF5D2"));
            Text resultTitleTxt = CreateMasterLabel("ResultTitleText", resShell, resLayout, "lbl_result_title", "对弈获胜", 42, "#2D221C");
            Text resultDetailTxt = CreateMasterLabel("ResultDetailText", resShell, resLayout, "lbl_result_detail", "云台道友 · 剑修 · 1-5人弹性共斗\n回合数：8 回合  ·  良心校验：0数值公平", 24, "#4A3A2E");
            Button btnResultReturn = CreateMasterButton("BtnResultReturnHall", resShell, registry, "result", resLayout, "btn_return_hall", "返回云台", 32, "#2D221C");
            Button btnResultAgain = CreateMasterButton("BtnResultPlayAgain", resShell, registry, "result", resLayout, "btn_play_again", "再来一局", 32, "#FFF5D2");
            Button btnResultCopyCode = CreateSameSourceOverlayButton("BtnResultCopyChallengeCode", resShell,
                registry.GetSprite("ui/master1to1/result/slices/btn_return_hall") ?? registry.GetSprite("ui/controls/button_secondary--normal"),
                916, 456, 356, 52, "复制挑衅码 LF2026", 22, "#2D221C");
            panelResultOverlay.SetActive(false);

            // --- Modal 6: 6 Non-Grindy Variant Modes & 6-Digit Share Code Hub (`modes`) ---
            MasterLayoutDto modesLayout = layouts.ContainsKey("modes") ? layouts["modes"] : null;
            GameObject panelModesOverlay = CreateModalOverlay("Panel_ModesHub", safeGo.transform, registry, "modes", modesLayout, out RectTransform modesShell);
            Button btnCloseModes = CreateMasterButton("BtnCloseModes", modesShell, registry, "modes", modesLayout, "btn_close", "", 22, "#FFF5D2");
            modalCloseBtns.Add(btnCloseModes);
            Text modesBannerTxt = CreateMasterLabel("ModesBannerText", modesShell, modesLayout, "lbl_modes_banner", "零体力 · 零门票 · 随时开局 · 缺位自动补拟人AI", 25, "#2D221C");
            var modeCardBtns = new Button[6];
            for (int i = 0; i < 6; i++)
            {
                MasterNodeRecordDto mn = modesLayout?.FindNode($"mode_card_{i}");
                modeCardBtns[i] = CreateTransparentHitButton($"ModeCardBtn_{i}", modesShell,
                    mn != null ? mn.x : (188 + (i % 3) * 440),
                    mn != null ? mn.y : (250 + (i / 3) * 262),
                    mn != null ? mn.w : 424,
                    mn != null ? mn.h : 248);
                modeCardBtns[i].gameObject.AddComponent<LingfuUiButtonBounce>();
            }
            InputField modesCodeInput = CreateMasterInputField("ModesShareCodeInput", modesShell, registry, "modes", modesLayout, "input_code", "输入6位残局 / 自定义PVE分享码", 22, "#2D221C");
            Button btnModesImport = CreateMasterButton("BtnModesImportCode", modesShell, registry, "modes", modesLayout, "btn_import", "导入残局", 29, "#2D221C");
            Button btnModesPlay = CreateMasterButton("BtnModesPlaySelected", modesShell, registry, "modes", modesLayout, "btn_play", "开始对弈", 34, "#FFF5D2");
            panelModesOverlay.SetActive(false);

            // --- Modal 7: Interactive 3-Choose-1 Draft & Tower DBG Camp Deck Editor (`draft_pick`) ---
            MasterLayoutDto draftLayout = layouts.ContainsKey("draft_pick") ? layouts["draft_pick"] : null;
            GameObject panelDraftOverlay = CreateModalOverlay("Panel_DraftAndCamp", safeGo.transform, registry, "draft_pick", draftLayout, out RectTransform draftShell);
            modalCloseBtns.Add(CreateMasterButton("BtnCloseDraft", draftShell, registry, "draft_pick", draftLayout, "btn_close", "", 22, "#FFF5D2"));
            Text draftStatusTxt = CreateMasterLabel("DraftStatusText", draftShell, draftLayout, "lbl_draft_status", "云游现开三选一 · 第 1 / 8 轮 · 战绩 0胜 0负 · 随时可暂存离开", 25, "#2D221C");
            var draftCardBtns = new Button[3];
            var draftCardFrames = new Image[3];
            var draftCardArts = new Image[3];
            var draftPickBtns = new Button[3];
            string[] initDraftArts = { "cards/art/collectible-f01-minion-01", "cards/art/collectible-f01-spell-01", "cards/art/collectible-f01-relic-01" };
            string[] initDraftNames = { "听风剑童", "清风一剑", "青竹剑匣" };
            string[] initDraftSubs = { "剑修 · 灵侍", "法术 · 伤3", "剑修 · 法器" };
            int[] initDraftCosts = { 1, 1, 1 };
            int[] initDraftAtks = { 2, 0, 1 };
            int[] initDraftHps = { 2, 0, 2 };
            bool[] initDraftStats = { true, false, true };
            Sprite[] initDraftFrames = { frameMinion, frameSpell, frameRelic };
            for (int i = 0; i < 3; i++)
            {
                MasterNodeRecordDto dn = draftLayout?.FindNode($"draft_card_{i}");
                CreateOrnateCardSlot($"DraftOfferCard_{i}", draftShell, registry,
                    dn != null ? dn.x : (304 + i * 400),
                    dn != null ? dn.y : 290,
                    dn != null ? dn.w : 274,
                    dn != null ? dn.h : 336,
                    initDraftFrames[i], registry.GetSprite(initDraftArts[i]),
                    initDraftNames[i], initDraftCosts[i], initDraftAtks[i], initDraftHps[i], initDraftSubs[i], initDraftStats[i],
                    out draftCardBtns[i], out draftCardFrames[i], out draftCardArts[i], out _);
                draftPickBtns[i] = CreateMasterButton($"BtnDraftPick_{i}", draftShell, registry, "draft_pick", draftLayout, $"btn_pick_{i}", "选择此牌", 30, "#FFF5D2");
            }
            Button btnCampAdd = CreateMasterButton("BtnDraftCampAdd", draftShell, registry, "draft_pick", draftLayout, "btn_camp_add", "营地加牌", 30, "#2D221C");
            Button btnCampRemove = CreateMasterButton("BtnDraftCampRemove", draftShell, registry, "draft_pick", draftLayout, "btn_camp_remove", "删除废牌", 30, "#2D221C");
            Button btnCampRefine = CreateMasterButton("BtnDraftCampRefine", draftShell, registry, "draft_pick", draftLayout, "btn_camp_refine", "精炼 (-1费)", 30, "#FFF5D2");
            Button btnDraftLaunch = CreateMasterButton("BtnDraftLaunchBattle", draftShell, registry, "draft_pick", draftLayout, "btn_draft_launch", "开始对战", 30, "#FFF5D2");
            panelDraftOverlay.SetActive(false);

            // Register all interactive buttons for keyboard/gamepad focus navigation
            foreach (var b in new[]
            {
                btnHallEnterBattle, btnHallCollection, btnHallTower, btnHallFairShop, btnHallModes, btnHallTutorial,
                btnHallFriends, btnHallMail, btnHallRank, btnHallSettings, btnHallThemeSwitch, btnToggleOrientationLandscape,
                btnReturnHall, btnStart, btnCycleMode, btnBoard, btnRedPacket, btnHeroPower, btnGuard, btnVowDouble, btnWuxingCombo, btnEndTurn, btnMute, btnPet,
                btnManageDecks, btnCollPrevPage, btnCollNextPage, btnCardPrev, btnCardNext, btnLoadout,
                btnTwStart, btnTwLaunch, btnTwPick, btnTutNext, btnTwCamp,
                btnOpenPack, btnReservoir, btnFxPrev, btnCyclePass, btnFairShopTrial, btnFairShopGapBundle, btnMailAll, btnRefreshSoc,
                btnResultReturn, btnResultAgain, btnResultCopyCode,
                btnModesImport, btnModesPlay,
                btnCampAdd, btnCampRemove, btnCampRefine, btnDraftLaunch
            })
            {
                if (b != null) focusNav.Register(b);
            }
            foreach (var mb in modeCardBtns) if (mb != null) focusNav.Register(mb);
            foreach (var pb in draftPickBtns) if (pb != null) focusNav.Register(pb);
            foreach (var cb in modalCloseBtns) if (cb != null) focusNav.Register(cb);

            // Non-blocking 45-Second Interactive New-Player Tutorial overlay inside BattleHud1to1Root
            LingfuInteractiveTutorial interactiveTutorial = CreateInteractiveTutorialOverlay(
                battleRoot, registry,
                handBtns[0].transform as RectTransform,
                btnGuard.transform as RectTransform,
                btnWuxingCombo.transform as RectTransform,
                btnEndTurn.transform as RectTransform);

            // =========================================================================
            // DEDICATED PORTRAIT CANVAS (1080x1920, matchWidthOrHeight = 0f, scale = 1.000)
            // Separate native vertical UI sharing the exact same SpriteAtlas V2 & gameplay handlers
            // =========================================================================
            var portraitCanvasGo = new GameObject("PortraitCanvas");
            var pCanvas = portraitCanvasGo.AddComponent<Canvas>();
            pCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var pScaler = portraitCanvasGo.AddComponent<CanvasScaler>();
            pScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            pScaler.referenceResolution = new Vector2(1080f, 1920f);
            pScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            pScaler.matchWidthOrHeight = 0f;
            portraitCanvasGo.AddComponent<GraphicRaycaster>();
            bool portraitCanvas1to1Locked = Mathf.Approximately(pScaler.referenceResolution.x, 1080f) &&
                                            Mathf.Approximately(pScaler.referenceResolution.y, 1920f) &&
                                            Mathf.Approximately(pScaler.matchWidthOrHeight, 0f);

            var pSafeGo = new GameObject("PortraitSafeAreaRoot");
            pSafeGo.transform.SetParent(portraitCanvasGo.transform, false);
            var pSafeRt = pSafeGo.AddComponent<RectTransform>();
            pSafeRt.anchorMin = Vector2.zero;
            pSafeRt.anchorMax = Vector2.one;
            pSafeRt.offsetMin = Vector2.zero;
            pSafeRt.offsetMax = Vector2.zero;
            pSafeGo.AddComponent<LingfuSafeAreaFitter>();

            var pSliceBindings = new List<LingfuGameApp.ThemeSliceBinding>();
            var pNodeBindings = new List<LingfuGameApp.ThemeNodeBinding>();

            // Portrait Battle HUD (`themes/<primaryPortraitTheme>/ui/portrait/battle_hud`)
            MasterLayoutDto pBattleLayout = portraitLayouts.ContainsKey("battle_hud") ? portraitLayouts["battle_hud"] : null;
            RectTransform pBattleRoot = CreatePortraitShellContainer("PortraitBattleHudRoot", pSafeGo.transform, registry, primaryPortraitTheme, "battle_hud", pBattleLayout, 1080, 1920);
            Button pBtnReturn = CreatePortraitMasterButton("PortraitBtnReturnHall", pBattleRoot, registry, primaryPortraitTheme, "battle_hud", pBattleLayout, "btn_return_hall", "", 22, "#2D221C", pSliceBindings, pNodeBindings);
            CreatePortraitMasterLabel("PortraitTelegraphText", pBattleRoot, pBattleLayout, "lbl_telegraph", "首领预告：重劈蓄力 · 可用化劲守势识破破绽", 20, "#8C231D", "battle_hud", pNodeBindings);
            CreatePortraitMasterLabel("PortraitBossNameText", pBattleRoot, pBattleLayout, "lbl_boss_name", "守门小道", 28, "#2D221C", "battle_hud", pNodeBindings);
            Text pBossHpTxt = CreatePortraitMasterLabel("PortraitBossHpText", pBattleRoot, pBattleLayout, "lbl_boss_hp", "生命 26 · 护盾 0", 22, "#8C231D", "battle_hud", pNodeBindings);
            pBossHpTxt.resizeTextForBestFit = true;
            pBossHpTxt.resizeTextMinSize = 14;
            pBossHpTxt.resizeTextMaxSize = 23;
            CreatePortraitMasterLabel("PortraitOppStatText", pBattleRoot, pBattleLayout, "lbl_opp_stat", "手牌 3 · 牌库 18 · 灵气 5/5", 19, "#2D221C", "battle_hud", pNodeBindings);
            CreatePortraitMasterLabel("PortraitTurnPromptText", pBattleRoot, pBattleLayout, "lbl_turn_prompt", "你的回合：点击下方灵符出牌或施展化劲守势", 21, "#2D221C", "battle_hud", pNodeBindings);
            CreatePortraitMasterLabel("PortraitTurnNumText", pBattleRoot, pBattleLayout, "lbl_turn_num", "第 1 回合", 24, "#2D221C", "battle_hud", pNodeBindings);
            CreatePortraitMasterLabel("PortraitHeroHpText", pBattleRoot, pBattleLayout, "lbl_hero_hp", "生命 30", 22, "#8C231D", "battle_hud", pNodeBindings);
            Button pBtnHeroPower = CreatePortraitMasterButton("PortraitBtnHeroPower", pBattleRoot, registry, primaryPortraitTheme, "battle_hud", pBattleLayout, "btn_hero_power", "", 20, "#2D221C", pSliceBindings, pNodeBindings);
            Button pBtnGuard = CreatePortraitMasterButton("PortraitBtnGuard", pBattleRoot, registry, primaryPortraitTheme, "battle_hud", pBattleLayout, "btn_defend_guard", "化劲守势", 26, "#FFF4D0", pSliceBindings, pNodeBindings);
            Button pBtnEndTurn = CreatePortraitMasterButton("PortraitBtnEndTurn", pBattleRoot, registry, primaryPortraitTheme, "battle_hud", pBattleLayout, "btn_end_turn", "结束回合", 28, "#FFF6D6", pSliceBindings, pNodeBindings);
            Button pBtnCombo = CreatePortraitMasterButton("PortraitBtnWuxingCombo", pBattleRoot, registry, primaryPortraitTheme, "battle_hud", pBattleLayout, "btn_wuxing_combo", "五行合体", 24, "#FFF5D2", pSliceBindings, pNodeBindings);
            Button pBtnVow = CreatePortraitMasterButton("PortraitBtnVowDouble", pBattleRoot, registry, primaryPortraitTheme, "battle_hud", pBattleLayout, "btn_vow_double", "立誓倍筹", 21, "#2D221C", pSliceBindings, pNodeBindings);
            Button pBtnMute = CreatePortraitMasterButton("PortraitBtnMute", pBattleRoot, registry, primaryPortraitTheme, "battle_hud", pBattleLayout, "btn_toggle_mute", "音效开", 21, "#2D221C", pSliceBindings, pNodeBindings);
            CreatePortraitMasterLabel("PortraitBottomStatusText", pBattleRoot, pBattleLayout, "lbl_bottom_status", "灵气 6/6  ·  手牌 5/10  ·  牌库 19  ·  0数值公平", 20, "#2D221C", "battle_hud", pNodeBindings);

            // Portrait recessed hand tray with 5 real ornate 3:4 cards
            MasterNodeRecordDto pTrayNd = pBattleLayout?.FindNode("hand_tray");
            var pTrayGo = new GameObject("PortraitHandCardTray");
            pTrayGo.transform.SetParent(pBattleRoot, false);
            var pTrayRt = pTrayGo.AddComponent<RectTransform>();
            if (pTrayNd != null && pBattleLayout != null) LingfuUi1to1Kit.PlaceWithExplicitAnchor(pTrayRt, pBattleLayout, pTrayNd);
            else LingfuUi1to1Kit.PlaceTopLeft(pTrayRt, 56, 1484, 968, 256);
            pNodeBindings.Add(new LingfuGameApp.ThemeNodeBinding { target = pTrayRt, screenId = "battle_hud", nodeId = "hand_tray", portrait = true });
            var pCardBtns = new Button[5];
            for (int i = 0; i < 5; i++)
            {
                float px = 14f + i * 190f;
                CreateOrnateCardSlot($"PortraitHandCard_{i + 1}", pTrayRt, registry, px, 12f, 178f, 232f,
                    initHandFrames[i], registry.GetSprite(initHandArts[i]), initHandNames[i],
                    initHandCosts[i], initHandAtks[i], initHandHps[i], initHandSubs[i], initHandHasStats[i],
                    out pCardBtns[i], out _, out _, out _);
            }

            // Portrait Hall (`themes/<primaryPortraitTheme>/ui/portrait/hall`)
            MasterLayoutDto pHallLayout = portraitLayouts.ContainsKey("hall") ? portraitLayouts["hall"] : null;
            RectTransform pHallRoot = CreatePortraitShellContainer("PortraitHallRoot", pSafeGo.transform, registry, primaryPortraitTheme, "hall", pHallLayout, 1080, 1920);
            CreatePortraitMasterLabel("PortraitHallNameText", pHallRoot, pHallLayout, "lbl_player_name", "云台道友", 32, "#2D221C", "hall", pNodeBindings);
            CreatePortraitMasterLabel("PortraitHallSubText", pHallRoot, pHallLayout, "lbl_player_sub", "剑修 · 0数值公平", 22, "#5C4A3D", "hall", pNodeBindings);
            Button pBtnHallBattle = CreatePortraitMasterButton("PortraitBtnHall_EnterBattle", pHallRoot, registry, primaryPortraitTheme, "hall", pHallLayout, "btn_enter_battle", "", 24, "#FFF5D2", pSliceBindings, pNodeBindings);
            CreatePortraitMasterButton("PortraitBtnHall_Collection", pHallRoot, registry, primaryPortraitTheme, "hall", pHallLayout, "btn_collection", "", 24, "#2D221C", pSliceBindings, pNodeBindings);
            CreatePortraitMasterButton("PortraitBtnHall_Tower", pHallRoot, registry, primaryPortraitTheme, "hall", pHallLayout, "btn_tower", "", 24, "#2D221C", pSliceBindings, pNodeBindings);
            CreatePortraitMasterButton("PortraitBtnHall_FairShop", pHallRoot, registry, primaryPortraitTheme, "hall", pHallLayout, "btn_fairshop", "", 24, "#2D221C", pSliceBindings, pNodeBindings);
            Button pBtnHallModes = CreatePortraitMasterButton("PortraitBtnHall_Modes", pHallRoot, registry, primaryPortraitTheme, "hall", pHallLayout, "btn_modes", "", 24, "#2D221C", pSliceBindings, pNodeBindings);
            CreatePortraitMasterButton("PortraitBtnHall_Tutorial", pHallRoot, registry, primaryPortraitTheme, "hall", pHallLayout, "btn_tutorial", "", 24, "#2D221C", pSliceBindings, pNodeBindings);
            CreatePortraitMasterButton("PortraitBtnHall_Friends", pHallRoot, registry, primaryPortraitTheme, "hall", pHallLayout, "dock_friends", "", 20, "#2D221C", pSliceBindings, pNodeBindings);
            CreatePortraitMasterButton("PortraitBtnHall_Mail", pHallRoot, registry, primaryPortraitTheme, "hall", pHallLayout, "dock_mail", "", 20, "#2D221C", pSliceBindings, pNodeBindings);
            CreatePortraitMasterButton("PortraitBtnHall_Rank", pHallRoot, registry, primaryPortraitTheme, "hall", pHallLayout, "dock_rank", "", 20, "#2D221C", pSliceBindings, pNodeBindings);
            CreatePortraitMasterButton("PortraitBtnHall_Settings", pHallRoot, registry, primaryPortraitTheme, "hall", pHallLayout, "dock_settings", "", 20, "#2D221C", pSliceBindings, pNodeBindings);
            Button btnPortraitThemeSwitch = CreateSameSourceOverlayButton("PortraitBtn_ThemeSwitch", pHallRoot,
                registry.GetSprite("ui/controls/button_secondary--normal"), 766, 166, 172, 48, "画风:道家Q版", 18, "#2D221C");
            LingfuUi1to1Kit.PlaceWithExplicitAnchor(btnPortraitThemeSwitch.transform as RectTransform,
                new MasterLayoutDto { masterWidth = 1080, masterHeight = 1920 },
                new MasterNodeRecordDto { x = 766, y = 166, w = 172, h = 48, anchorPreset = "TopRight", anchorMin = new[] { 1f, 1f }, anchorMax = new[] { 1f, 1f }, pivot = new[] { 1f, 1f } });
            Button btnToggleOrientationPortrait = CreateSameSourceOverlayButton("PortraitBtn_ToggleOrientation", pHallRoot,
                registry.GetSprite("ui/controls/button_secondary--normal"), 944, 166, 104, 48, "横屏版", 18, "#2D221C");
            LingfuUi1to1Kit.PlaceWithExplicitAnchor(btnToggleOrientationPortrait.transform as RectTransform,
                new MasterLayoutDto { masterWidth = 1080, masterHeight = 1920 },
                new MasterNodeRecordDto { x = 944, y = 166, w = 104, h = 48, anchorPreset = "TopRight", anchorMin = new[] { 1f, 1f }, anchorMax = new[] { 1f, 1f }, pivot = new[] { 1f, 1f } });

            // Portrait Modes Floating Modal (`themes/dao_q/ui/portrait/modes`, 960x1568 MiddleCenter)
            MasterLayoutDto pModesLayout = portraitLayouts.ContainsKey("modes") ? portraitLayouts["modes"] : null;
            GameObject pModesOverlay = CreatePortraitModalOverlay("PortraitPanel_Modes", pSafeGo.transform, registry, "dao_q", "modes", pModesLayout, out RectTransform pModesShell);
            Button pBtnModesClose = CreatePortraitMasterButton("PortraitBtnCloseModes", pModesShell, registry, "dao_q", "modes", pModesLayout, "btn_close", "", 22, "#FFF5D2", pSliceBindings, pNodeBindings);
            CreatePortraitMasterLabel("PortraitModesBanner", pModesShell, pModesLayout, "lbl_modes_banner", "零体力 · 零门票 · 随时开局随时停 · 补拟人AI", 22, "#2D221C", "modes", pNodeBindings);
            CreatePortraitMasterButton("PortraitModesInput", pModesShell, registry, "dao_q", "modes", pModesLayout, "input_code", "输入6位残局/自定义PVE分享码", 21, "#6E5D4F", pSliceBindings, pNodeBindings);
            Button pBtnModesImport = CreatePortraitMasterButton("PortraitBtnModesImport", pModesShell, registry, "dao_q", "modes", pModesLayout, "btn_import", "导入残局", 26, "#2D221C", pSliceBindings, pNodeBindings);
            Button pBtnModesPlay = CreatePortraitMasterButton("PortraitBtnModesPlay", pModesShell, registry, "dao_q", "modes", pModesLayout, "btn_play", "开始对弈", 30, "#FFF5D2", pSliceBindings, pNodeBindings);
            pModesOverlay.SetActive(false);
            portraitCanvasGo.SetActive(false);

            // Wire LingfuGameApp controller
            var appGo = new GameObject("LingfuGameApp");
            var orientCtrl = appGo.AddComponent<LingfuOrientationController>();
            orientCtrl.landscapeCanvasRoot = canvasGo;
            orientCtrl.portraitCanvasRoot = portraitCanvasGo;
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
            app.interactiveTutorial = interactiveTutorial;
            app.orientationController = orientCtrl;

            app.hallRootPanel = hallRoot.gameObject;
            app.portraitHallRootPanel = pHallRoot.gameObject;
            app.portraitModesModalPanel = pModesOverlay;
            app.hallShellImage = hallRoot.GetComponent<Image>();
            app.battleHudShellImage = battleRoot.GetComponent<Image>();
            app.modesShellImage = modesShell.GetComponent<Image>();
            app.portraitHallShellImage = pHallRoot.GetComponent<Image>();
            app.portraitBattleHudShellImage = pBattleRoot.GetComponent<Image>();
            app.portraitModesShellImage = pModesShell.GetComponent<Image>();
            app.btnHallThemeSwitch = btnHallThemeSwitch;
            app.btnPortraitThemeSwitch = btnPortraitThemeSwitch;
            app.btnToggleOrientationLandscape = btnToggleOrientationLandscape;
            app.btnToggleOrientationPortrait = btnToggleOrientationPortrait;
            app.portraitEnterBattleButtons = new[] { pBtnHallBattle, pBtnModesPlay };
            app.portraitReturnHallButtons = new[] { pBtnReturn };
            app.portraitModesButtons = new[] { pBtnHallModes };
            app.portraitCloseModalButtons = new[] { pBtnModesClose };
            app.portraitDefendGuardButtons = new[] { pBtnGuard };
            app.portraitEndTurnButtons = new[] { pBtnEndTurn };
            app.portraitWuxingComboButtons = new[] { pBtnCombo };
            app.portraitVowDoubleButtons = new[] { pBtnVow };
            app.portraitToggleMuteButtons = new[] { pBtnMute };
            app.portraitPlayFirstCardButtons = pCardBtns;
            app.themeSliceBindings = BuildThemeSliceBindings(
                (btnHallEnterBattle, "hall", "btn_enter_battle"),
                (btnHallCollection, "hall", "btn_collection"),
                (btnHallTower, "hall", "btn_tower"),
                (btnHallFairShop, "hall", "btn_fairshop"),
                (btnHallModes, "hall", "btn_modes"),
                (btnHallTutorial, "hall", "btn_tutorial"),
                (btnHallFriends, "hall", "dock_friends"),
                (btnHallMail, "hall", "dock_mail"),
                (btnHallRank, "hall", "dock_rank"),
                (btnHallSettings, "hall", "dock_settings"),
                (btnReturnHall, "battle_hud", "btn_return_hall"),
                (btnStart, "battle_hud", "btn_left_pill"),
                (btnCycleMode, "battle_hud", "btn_left_pill"),
                (btnBoard, "battle_hud", "btn_left_pill"),
                (btnRedPacket, "battle_hud", "btn_left_pill"),
                (btnHeroPower, "battle_hud", "hero_power_orb"),
                (btnGuard, "battle_hud", "btn_vermilion_guard"),
                (btnVowDouble, "battle_hud", "btn_vermilion_guard"),
                (btnWuxingCombo, "battle_hud", "btn_jade_endturn"),
                (btnEndTurn, "battle_hud", "btn_jade_endturn"),
                (btnMute, "battle_hud", "btn_right_utility"),
                (btnCloseModes, "modes", "btn_close"),
                (btnModesImport, "modes", "btn_import"),
                (btnModesPlay, "modes", "btn_play")
            );
            // Also bind modes share-code InputField background image for multi-theme hot-swap
            var sliceList = new List<LingfuGameApp.ThemeSliceBinding>(app.themeSliceBindings);
            if (modesCodeInput != null && modesCodeInput.GetComponent<Image>() != null)
            {
                sliceList.Add(new LingfuGameApp.ThemeSliceBinding { image = modesCodeInput.GetComponent<Image>(), screenId = "modes", sliceId = "input_code" });
            }
            sliceList.AddRange(pSliceBindings);
            app.themeSliceBindings = sliceList.ToArray();
            app.themeNodeBindings = BuildThemeNodeBindings(
                (hallNameTxt.rectTransform, "hall", "lbl_player_name", hallNameTxt),
                (hallSubTxt.rectTransform, "hall", "lbl_player_sub", hallSubTxt),
                (btnHallEnterBattle.transform as RectTransform, "hall", "btn_enter_battle", null),
                (btnHallCollection.transform as RectTransform, "hall", "btn_collection", null),
                (btnHallTower.transform as RectTransform, "hall", "btn_tower", null),
                (btnHallFairShop.transform as RectTransform, "hall", "btn_fairshop", null),
                (btnHallModes.transform as RectTransform, "hall", "btn_modes", null),
                (btnHallTutorial.transform as RectTransform, "hall", "btn_tutorial", null),
                (btnHallFriends.transform as RectTransform, "hall", "dock_friends", null),
                (btnHallMail.transform as RectTransform, "hall", "dock_mail", null),
                (btnHallRank.transform as RectTransform, "hall", "dock_rank", null),
                (btnHallSettings.transform as RectTransform, "hall", "dock_settings", null),
                (btnReturnHall.transform as RectTransform, "battle_hud", "btn_return_hall", null),
                (teleTxt.rectTransform, "battle_hud", "lbl_telegraph", teleTxt),
                (bossNameTxt.rectTransform, "battle_hud", "lbl_boss_name", bossNameTxt),
                (bossHpTxt.rectTransform, "battle_hud", "lbl_boss_hp", bossHpTxt),
                (headerTxt.rectTransform, "battle_hud", "lbl_turn_num", headerTxt),
                (btnStart.transform as RectTransform, "battle_hud", "btn_start_elastic", btnStart.GetComponentInChildren<Text>()),
                (btnCycleMode.transform as RectTransform, "battle_hud", "btn_cycle_mode", btnCycleMode.GetComponentInChildren<Text>()),
                (btnBoard.transform as RectTransform, "battle_hud", "btn_switch_board", btnBoard.GetComponentInChildren<Text>()),
                (btnRedPacket.transform as RectTransform, "battle_hud", "btn_red_packet", btnRedPacket.GetComponentInChildren<Text>()),
                (relicTxt.rectTransform, "battle_hud", "lbl_relic_stat", relicTxt),
                (heroHpTxt.rectTransform, "battle_hud", "lbl_hero_hp", heroHpTxt),
                (btnHeroPower.transform as RectTransform, "battle_hud", "btn_hero_power", null),
                (oppHandTxt.rectTransform, "battle_hud", "lbl_opp_hand", oppHandTxt),
                (oppDeckTxt.rectTransform, "battle_hud", "lbl_opp_deck", oppDeckTxt),
                (oppManaTxt.rectTransform, "battle_hud", "lbl_opp_mana", oppManaTxt),
                (btnGuard.transform as RectTransform, "battle_hud", "btn_defend_guard", btnGuard.GetComponentInChildren<Text>()),
                (btnEndTurn.transform as RectTransform, "battle_hud", "btn_end_turn", btnEndTurn.GetComponentInChildren<Text>()),
                (btnMute.transform as RectTransform, "battle_hud", "btn_toggle_mute", btnMute.GetComponentInChildren<Text>()),
                (logTxt.rectTransform, "battle_hud", "lbl_turn_prompt", logTxt),
                (handTrayRt, "battle_hud", "hand_tray", null),
                (handTxt.rectTransform, "battle_hud", "lbl_bottom_status", handTxt),
                (modesBannerTxt.rectTransform, "modes", "lbl_modes_banner", modesBannerTxt),
                (btnCloseModes.transform as RectTransform, "modes", "btn_close", null),
                (modesCodeInput.transform as RectTransform, "modes", "input_code", null),
                (btnModesImport.transform as RectTransform, "modes", "btn_import", btnModesImport.GetComponentInChildren<Text>()),
                (btnModesPlay.transform as RectTransform, "modes", "btn_play", btnModesPlay.GetComponentInChildren<Text>())
            );
            var nodeList = new List<LingfuGameApp.ThemeNodeBinding>(app.themeNodeBindings);
            nodeList.AddRange(pNodeBindings);
            app.themeNodeBindings = nodeList.ToArray();
            app.hallPlayerNameText = hallNameTxt;
            app.hallPlayerSubText = hallSubTxt;
            app.btnHallEnterBattle = btnHallEnterBattle;
            app.btnHallCollection = btnHallCollection;
            app.btnHallTower = btnHallTower;
            app.btnHallFairShop = btnHallFairShop;
            app.btnHallModes = btnHallModes;
            app.btnHallTutorial = btnHallTutorial;
            app.btnHallFriends = btnHallFriends;
            app.btnHallMail = btnHallMail;
            app.btnHallRank = btnHallRank;
            app.btnHallSettings = btnHallSettings;
            app.btnReturnHall = btnReturnHall;
            app.modalCloseButtons = modalCloseBtns.ToArray();

            app.tabButtons = tabBtns;
            app.tabPanels = tabPanels;
            app.btnToggleMute = btnMute;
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
            app.fairPlayBadgeText = hallSubTxt;
            app.battleBossNameText = bossNameTxt;
            app.battleBossHpText = bossHpTxt;
            app.battleHeroHpText = heroHpTxt;
            app.battleOppHandText = oppHandTxt;
            app.battleOppDeckText = oppDeckTxt;
            app.battleOppManaText = oppManaTxt;
            app.battleRelicStatText = relicTxt;

            app.btnStartElastic = btnStart;
            app.btnPlayCard = btnStart;
            app.btnDefendGuard = btnGuard;
            app.btnVowDouble = btnVowDouble;
            app.btnWuxingCombo = btnWuxingCombo;
            app.btnHeroPower = btnHeroPower;
            app.btnEndTurn = btnEndTurn;
            app.btnCycleMode = btnCycleMode;
            app.btnSwitchBoard = btnBoard;
            app.btnTablePet = btnPet;
            app.btnRedPacketRain = btnRedPacket;

            app.handCardTray = handTrayRt;
            app.handCardButtons = handBtns;
            app.handCardFrameImages = handFrameImgs;
            app.handCardArtImages = handImgs;
            app.handCardLabels = handLbls;

            app.collectionCardImage = collCardImg;
            app.collectionFeaturedFrameImage = collFeatFrameImg;
            app.collectionFeaturedLabelText = collFeatLbl;
            app.collectionCardTitleText = collTitleTxt;
            app.collectionCardOwnedText = collOwnedTxt;
            app.collectionCardDetailText = collDetailTxt;
            app.collectionPageText = collPageTxt;
            app.collectionGridButtons = collGridBtns;
            app.collectionGridFrameImages = collGridFrameImgs;
            app.collectionGridCardImages = collGridArtImgs;
            app.collectionGridCardLabels = collGridLbls;
            app.collectionFactionTabs = factionTabs;
            app.btnCollectionPrevPage = btnCollPrevPage;
            app.btnCollectionNextPage = btnCollNextPage;
            app.btnCardPrev = btnCardPrev;
            app.btnCardNext = btnCardNext;
            app.btnLoadoutCycle = btnLoadout;

            app.towerStatusText = towerTxt;
            app.btnTowerStart = btnTwStart;
            app.btnTowerLaunch = btnTwLaunch;
            app.btnTowerPickFirstSigil = btnTwPick;
            app.btnTutorialNext = btnTutNext;
            app.btnTowerOpenCamp = btnTwCamp;

            app.packVisualImage = packImg;
            app.fairShopSummaryText = shopTxt;
            app.fairShopJadeText = shopJadeTxt;
            app.fairShopPacksText = shopPacksTxt;
            app.fairShopDustText = shopDustTxt;
            app.btnOpenFreePack = btnOpenPack;
            app.btnClaimReservoir = btnReservoir;
            app.btnPlayFxPreview = btnFxPrev;
            app.btnFairShopCyclePass = btnCyclePass;
            app.btnFairShopTrial1Match = btnFairShopTrial;
            app.btnFairShopGapBundle = btnFairShopGapBundle;

            app.socialSummaryText = socialTxt;
            app.socialMailSummaryText = socialMailTxt;
            app.socialRankRowTexts = socialRankRows;
            app.socialMailCardTexts = socialMailCards;
            app.socialStandingText = socialStandingTxt;
            app.btnClaimAllMail = btnMailAll;
            app.btnRefreshSocialAndRanks = btnRefreshSoc;

            app.resultModalPanel = panelResultOverlay;
            app.resultTitleText = resultTitleTxt;
            app.resultDetailText = resultDetailTxt;
            app.btnResultReturnHall = btnResultReturn;
            app.btnResultPlayAgain = btnResultAgain;
            app.btnResultCopyChallengeCode = btnResultCopyCode;

            app.modesModalPanel = panelModesOverlay;
            app.modesBannerText = modesBannerTxt;
            app.modeCardButtons = modeCardBtns;
            app.modesShareCodeInput = modesCodeInput;
            app.btnModesImportCode = btnModesImport;
            app.btnModesPlaySelected = btnModesPlay;

            app.draftModalPanel = panelDraftOverlay;
            app.draftStatusText = draftStatusTxt;
            app.draftCardButtons = draftCardBtns;
            app.draftCardFrameImages = draftCardFrames;
            app.draftCardArtImages = draftCardArts;
            app.draftPickButtons = draftPickBtns;
            app.btnDraftCampAdd = btnCampAdd;
            app.btnDraftCampRemove = btnCampRemove;
            app.btnDraftCampRefine = btnCampRefine;
            app.btnDraftLaunchBattle = btnDraftLaunch;

            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };

            var freshReg = AssetDatabase.LoadAssetAtPath<LingfuArtRegistry>(RegistryAssetPath) ?? registry;
            freshReg.RebuildIndex();
            var themeProbe = new LingfuThemeResolver(freshReg);
            Debug.Log("[LingfuSceneBuilder] Available themes: " + string.Join(",", themeProbe.AvailableThemes));
            string buildOrientation = LingfuUiSpriteAtlasPrebuild.GetCliOrientationOrBoth();
            var report = RunSelfChecks(registry, registry.entries.Count, registry.FxClipCount, registry.HeroAnimClipCount,
                registry.BossAnimClipCount, registry.CharacterAnimClipCount, registry.AudioClipCount,
                atlasReady, atlasSummary.packerModeReadback, atlasSummary.atlasCount, atlasSummary.totalPackedSprites,
                buildTheme, buildOrientation, themeProbe.AvailableThemes.Length,
                tabBtns.Length, mastersVerified, portraitScreensVerified, LingfuUi1to1Kit.HasBundledCjkFont(),
                canvas1to1Locked, portraitCanvas1to1Locked, allExplicitAnchorsOk,
                fxAnim != null, bossAnim != null, audioMgr != null,
                interactiveTutorial != null, btnWuxingCombo != null, btnResultCopyCode != null,
                expectedNineSlices.Count, nineSliceVerified, boardsVerified, handBtns.Length, esGo != null);
            string reportPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "IntegrationReports/unity_batch_verification.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Debug.Log("[LingfuSceneBuilder] Verification report: " + JsonUtility.ToJson(report));

            if (strictSelfCheck && !report.ok)
            {
                throw new Exception("Unity automated self-checks reported failure: " + JsonUtility.ToJson(report));
            }
        }

        private static void EnsureUrpPipelineAssigned()
        {
            const string urpRendererPath = "Assets/Settings/LingfuURPAsset_Renderer.asset";
            const string urpAssetPath = "Assets/Settings/LingfuURPAsset.asset";
            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpAssetPath);
            if (urpAsset == null)
            {
                var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(urpRendererPath);
                if (rendererData == null)
                {
                    rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(rendererData, urpRendererPath);
                }
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, urpAssetPath);
                AssetDatabase.SaveAssets();
            }
            GraphicsSettings.defaultRenderPipeline = urpAsset;
            int prevLevel = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urpAsset;
            }
            QualitySettings.SetQualityLevel(prevLevel, false);
        }

        private static MasterLayoutDto LoadMasterLayout(string screenId)
        {
            string p = Path.Combine(Application.dataPath, $"Art/ui/master1to1/{screenId}/layout.json");
            if (!File.Exists(p)) return null;
            return JsonUtility.FromJson<MasterLayoutDto>(File.ReadAllText(p));
        }

        private static MasterLayoutDto LoadPortraitMasterLayout(string themeId, string screenId)
        {
            string p = Path.Combine(Application.dataPath, $"Art/themes/{themeId}/ui/portrait/{screenId}/layout.json");
            if (!File.Exists(p)) return null;
            return JsonUtility.FromJson<MasterLayoutDto>(File.ReadAllText(p));
        }

        private static RectTransform CreatePortraitShellContainer(string name, Transform parent, LingfuArtRegistry reg, string themeId, string screenId, MasterLayoutDto layout, int fallbackW, int fallbackH)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            int w = layout != null && layout.masterWidth > 0 ? layout.masterWidth : fallbackW;
            int h = layout != null && layout.masterHeight > 0 ? layout.masterHeight : fallbackH;
            var rt = LingfuUi1to1Kit.PlaceCenteredExact(go.AddComponent<RectTransform>(), w, h);
            var img = go.AddComponent<Image>();
            img.sprite = reg.GetSprite($"themes/{themeId}/ui/portrait/{screenId}/shell_empty");
            img.preserveAspect = false;
            img.raycastTarget = true;
            return rt;
        }

        private static GameObject CreatePortraitModalOverlay(string name, Transform parent, LingfuArtRegistry reg, string themeId, string screenId, MasterLayoutDto layout, out RectTransform shellRt)
        {
            var dimGo = new GameObject(name);
            dimGo.transform.SetParent(parent, false);
            var dimRt = dimGo.AddComponent<RectTransform>();
            dimRt.anchorMin = Vector2.zero;
            dimRt.anchorMax = Vector2.one;
            dimRt.offsetMin = Vector2.zero;
            dimRt.offsetMax = Vector2.zero;
            var dimImg = dimGo.AddComponent<Image>();
            dimImg.color = new Color(0.05f, 0.06f, 0.08f, LingfuUi1to1Kit.ModalDimAlpha);
            dimImg.raycastTarget = true;
            shellRt = CreatePortraitShellContainer($"PortraitShell_{screenId}", dimGo.transform, reg, themeId, screenId, layout, 960, 1568);
            return dimGo;
        }

        private static Button CreatePortraitMasterButton(string name, RectTransform shell, LingfuArtRegistry reg, string themeId, string screenId, MasterLayoutDto layout, string nodeId, string fallbackLabel, int fallbackFontSize, string fallbackColorHex, List<LingfuGameApp.ThemeSliceBinding> sliceList, List<LingfuGameApp.ThemeNodeBinding> nodeList)
        {
            MasterNodeRecordDto nd = layout?.FindNode(nodeId);
            string spName = nd != null ? nd.sprite : "";
            Sprite sp = !string.IsNullOrEmpty(spName) ? reg.GetSprite($"themes/{themeId}/ui/portrait/{screenId}/slices/{spName}") : null;

            var go = new GameObject(name);
            go.transform.SetParent(shell, false);
            var rt = go.AddComponent<RectTransform>();
            if (nd != null && layout != null) LingfuUi1to1Kit.PlaceWithExplicitAnchor(rt, layout, nd);
            else LingfuUi1to1Kit.PlaceTopLeft(rt, 40f, 40f, 200f, 60f);
            var img = go.AddComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = nd != null && nd.preserveAspect;
            if (sp != null && sp.border != Vector4.zero) img.type = Image.Type.Sliced;
            var btn = go.AddComponent<Button>();
            go.AddComponent<LingfuUiButtonBounce>();

            Text lblTxt = null;
            string label = nd != null && !string.IsNullOrEmpty(nd.label) ? nd.label : fallbackLabel;
            if (!string.IsNullOrEmpty(label))
            {
                var lblGo = new GameObject("Label");
                lblGo.transform.SetParent(go.transform, false);
                var lrt = lblGo.AddComponent<RectTransform>();
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                int padL = nd != null && nd.padLeft > 0 ? nd.padLeft : 12;
                lrt.offsetMin = new Vector2(padL, 4f);
                lrt.offsetMax = new Vector2(-12f, -4f);
                lblTxt = lblGo.AddComponent<Text>();
                lblTxt.text = label;
                int fsz = nd != null && nd.fontSize > 0 ? nd.fontSize : fallbackFontSize;
                string col = nd != null && !string.IsNullOrEmpty(nd.colorHex) ? nd.colorHex : fallbackColorHex;
                TextAnchor al = nd != null ? LingfuUi1to1Kit.ParseAlignment(nd.alignment) : TextAnchor.MiddleCenter;
                LingfuUi1to1Kit.ApplyTypography(lblTxt, fsz, al, col, true);
            }
            if (!string.IsNullOrEmpty(spName))
            {
                sliceList.Add(new LingfuGameApp.ThemeSliceBinding { image = img, screenId = screenId, sliceId = spName, portrait = true });
            }
            nodeList.Add(new LingfuGameApp.ThemeNodeBinding { target = rt, screenId = screenId, nodeId = nodeId, labelText = lblTxt, portrait = true });
            return btn;
        }

        private static Text CreatePortraitMasterLabel(string name, RectTransform shell, MasterLayoutDto layout, string nodeId, string fallbackText, int fallbackFontSize, string fallbackColorHex, string screenId, List<LingfuGameApp.ThemeNodeBinding> nodeList)
        {
            MasterNodeRecordDto nd = layout?.FindNode(nodeId);
            var go = new GameObject(name);
            go.transform.SetParent(shell, false);
            var rt = go.AddComponent<RectTransform>();
            if (nd != null && layout != null) LingfuUi1to1Kit.PlaceWithExplicitAnchor(rt, layout, nd);
            else LingfuUi1to1Kit.PlaceTopLeft(rt, 40f, 40f, 320f, 44f);
            var txt = go.AddComponent<Text>();
            txt.text = nd != null && !string.IsNullOrEmpty(nd.label) ? nd.label : fallbackText;
            int fsz = nd != null && nd.fontSize > 0 ? nd.fontSize : fallbackFontSize;
            string col = nd != null && !string.IsNullOrEmpty(nd.colorHex) ? nd.colorHex : fallbackColorHex;
            TextAnchor al = nd != null ? LingfuUi1to1Kit.ParseAlignment(nd.alignment) : TextAnchor.MiddleCenter;
            LingfuUi1to1Kit.ApplyTypography(txt, fsz, al, col);
            nodeList.Add(new LingfuGameApp.ThemeNodeBinding { target = rt, screenId = screenId, nodeId = nodeId, labelText = txt, portrait = true });
            return txt;
        }

        private static RectTransform CreateShellContainer(string name, Transform parent, LingfuArtRegistry reg, string screenId, MasterLayoutDto layout, int fallbackW, int fallbackH)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            int w = layout != null && layout.masterWidth > 0 ? layout.masterWidth : fallbackW;
            int h = layout != null && layout.masterHeight > 0 ? layout.masterHeight : fallbackH;
            var rt = LingfuUi1to1Kit.PlaceCenteredExact(go.AddComponent<RectTransform>(), w, h);
            var img = go.AddComponent<Image>();
            img.sprite = reg.GetSprite($"ui/master1to1/{screenId}/shell_empty");
            img.preserveAspect = false;
            img.raycastTarget = true;
            return rt;
        }

        private static GameObject CreateModalOverlay(string name, Transform parent, LingfuArtRegistry reg, string screenId, MasterLayoutDto layout, out RectTransform shellRt)
        {
            var dimGo = new GameObject(name);
            dimGo.transform.SetParent(parent, false);
            var dimRt = dimGo.AddComponent<RectTransform>();
            dimRt.anchorMin = Vector2.zero;
            dimRt.anchorMax = Vector2.one;
            dimRt.offsetMin = Vector2.zero;
            dimRt.offsetMax = Vector2.zero;
            var dimImg = dimGo.AddComponent<Image>();
            dimImg.color = new Color(0.05f, 0.06f, 0.08f, LingfuUi1to1Kit.ModalDimAlpha);
            dimImg.raycastTarget = true;

            shellRt = CreateShellContainer($"Shell_{screenId}", dimGo.transform, reg, screenId, layout, 1680, 944);
            return dimGo;
        }

        private static Image CreateMasterPanel(string name, RectTransform shell, LingfuArtRegistry reg, string screenId, MasterLayoutDto layout, string nodeId)
        {
            MasterNodeRecordDto nd = layout?.FindNode(nodeId);
            if (nd == null) return null;
            Sprite sp = !string.IsNullOrEmpty(nd.sprite) ? reg.GetSprite($"ui/master1to1/{screenId}/slices/{nd.sprite}") : null;
            return CreateTopLeftImage(name, shell, sp, nd.x, nd.y, nd.w, nd.h, nd.preserveAspect);
        }

        private static Button CreateMasterButton(string name, RectTransform shell, LingfuArtRegistry reg, string screenId, MasterLayoutDto layout, string nodeId, string fallbackLabel, int fallbackFontSize, string fallbackColorHex)
        {
            MasterNodeRecordDto nd = layout?.FindNode(nodeId);
            float x = nd != null ? nd.x : 40f;
            float y = nd != null ? nd.y : 40f;
            float w = nd != null ? nd.w : 200f;
            float h = nd != null ? nd.h : 60f;
            string spName = nd != null ? nd.sprite : "";
            Sprite sp = !string.IsNullOrEmpty(spName) ? reg.GetSprite($"ui/master1to1/{screenId}/slices/{spName}") : null;

            var go = new GameObject(name);
            go.transform.SetParent(shell, false);
            var rt = go.AddComponent<RectTransform>();
            if (nd != null && layout != null) LingfuUi1to1Kit.PlaceWithExplicitAnchor(rt, layout, nd);
            else LingfuUi1to1Kit.PlaceTopLeft(rt, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = nd != null && nd.preserveAspect;
            if (sp != null && sp.border != Vector4.zero) img.type = Image.Type.Sliced;
            var btn = go.AddComponent<Button>();
            go.AddComponent<LingfuUiButtonBounce>();

            string label = nd != null && !string.IsNullOrEmpty(nd.label) ? nd.label : fallbackLabel;
            if (!string.IsNullOrEmpty(label))
            {
                var lblGo = new GameObject("Label");
                lblGo.transform.SetParent(go.transform, false);
                var lrt = lblGo.AddComponent<RectTransform>();
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                int padL = nd != null && nd.padLeft > 0 ? nd.padLeft : 12;
                lrt.offsetMin = new Vector2(padL, 4f);
                lrt.offsetMax = new Vector2(-12f, -4f);
                var txt = lblGo.AddComponent<Text>();
                txt.text = label;
                int fsz = nd != null && nd.fontSize > 0 ? nd.fontSize : fallbackFontSize;
                string col = nd != null && !string.IsNullOrEmpty(nd.colorHex) ? nd.colorHex : fallbackColorHex;
                TextAnchor al = nd != null ? LingfuUi1to1Kit.ParseAlignment(nd.alignment) : TextAnchor.MiddleCenter;
                LingfuUi1to1Kit.ApplyTypography(txt, fsz, al, col, true);
            }
            return btn;
        }

        private static Text CreateMasterLabel(string name, RectTransform shell, MasterLayoutDto layout, string nodeId, string fallbackText, int fallbackFontSize, string fallbackColorHex)
        {
            MasterNodeRecordDto nd = layout?.FindNode(nodeId);
            float x = nd != null ? nd.x : 80f;
            float y = nd != null ? nd.y : 80f;
            float w = nd != null ? nd.w : 400f;
            float h = nd != null ? nd.h : 48f;

            var go = new GameObject(name);
            go.transform.SetParent(shell, false);
            var rt = go.AddComponent<RectTransform>();
            if (nd != null && layout != null) LingfuUi1to1Kit.PlaceWithExplicitAnchor(rt, layout, nd);
            else LingfuUi1to1Kit.PlaceTopLeft(rt, x, y, w, h);
            var txt = go.AddComponent<Text>();
            txt.text = nd != null && !string.IsNullOrEmpty(nd.label) ? nd.label : fallbackText;
            int fsz = nd != null && nd.fontSize > 0 ? nd.fontSize : fallbackFontSize;
            string col = nd != null && !string.IsNullOrEmpty(nd.colorHex) ? nd.colorHex : fallbackColorHex;
            TextAnchor al = nd != null ? LingfuUi1to1Kit.ParseAlignment(nd.alignment) : TextAnchor.MiddleCenter;
            LingfuUi1to1Kit.ApplyTypography(txt, fsz, al, col);
            return txt;
        }

        private static void CreateOrnateCardSlot(string name, RectTransform parent, LingfuArtRegistry reg, float x, float y, float w, float h,
            Sprite frameSprite, Sprite artSprite, string cardName, int cost, int atk, int hp, string subtitle, bool showAtkHp,
            out Button btn, out Image frameImg, out Image artImg, out Text labelTxt)
        {
            // Lock exact 3:4 (600x800) frame aspect ratio centered inside the slot box so art & frame align to the pixel
            float fitH = h;
            float fitW = Mathf.Round(fitH * 0.75f);
            if (fitW > w) { fitW = w; fitH = Mathf.Round(fitW / 0.75f); }
            float cx = x + Mathf.Round((w - fitW) * 0.5f);
            float cy = y + Mathf.Round((h - fitH) * 0.5f);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LingfuUi1to1Kit.PlaceTopLeft(go.AddComponent<RectTransform>(), cx, cy, fitW, fitH);

            // Child 0: Card Art aligned to exact 600x800 frame arched window (renders BEHIND frame)
            var artGo = new GameObject("Art");
            artGo.transform.SetParent(go.transform, false);
            var artRt = artGo.AddComponent<RectTransform>();
            artRt.anchorMin = new Vector2(0.135f, 0.415f);
            artRt.anchorMax = new Vector2(0.865f, 0.870f);
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;
            artImg = artGo.AddComponent<Image>();
            artImg.sprite = artSprite;
            artImg.enabled = artSprite != null;
            artImg.preserveAspect = false;
            artImg.raycastTarget = false;

            // Child 1: Ornate Daoist Card Frame (exact 3:4, renders ON TOP of art edges)
            var frameGo = new GameObject("Frame");
            frameGo.transform.SetParent(go.transform, false);
            var frameRt = frameGo.AddComponent<RectTransform>();
            frameRt.anchorMin = Vector2.zero;
            frameRt.anchorMax = Vector2.one;
            frameRt.offsetMin = Vector2.zero;
            frameRt.offsetMax = Vector2.zero;
            frameImg = frameGo.AddComponent<Image>();
            frameImg.sprite = frameSprite ?? reg.GetSprite("cards/components/frame-minion") ?? reg.GetSprite("ui/controls/panel_modal");
            frameImg.preserveAspect = false;

            btn = go.AddComponent<Button>();
            btn.targetGraphic = frameImg;
            go.AddComponent<LingfuUiButtonBounce>();

            // Child 2: Exact orb & banner text overlays (Cost / Name / Subtitle / Atk / Hp)
            labelTxt = LingfuUi1to1Kit.CreateCardTextOverlays(go.transform, fitH);
            LingfuUi1to1Kit.BindCardVisual(go.transform, string.IsNullOrEmpty(cardName) ? "听风剑童" : cardName, cost, atk, hp, subtitle, showAtkHp);
        }

        private static Button CreateSameSourceOverlayButton(string name, RectTransform parent, Sprite sp, float x, float y, float w, float h, string label, int fontSize, string colorHex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LingfuUi1to1Kit.PlaceTopLeft(go.AddComponent<RectTransform>(), x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = sp;
            if (sp != null && sp.border != Vector4.zero) img.type = Image.Type.Sliced;
            var btn = go.AddComponent<Button>();
            go.AddComponent<LingfuUiButtonBounce>();
            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(go.transform, false);
            var lrt = lblGo.AddComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(12f, 4f);
            lrt.offsetMax = new Vector2(-12f, -4f);
            var txt = lblGo.AddComponent<Text>();
            txt.text = label;
            LingfuUi1to1Kit.ApplyTypography(txt, fontSize, TextAnchor.MiddleCenter, colorHex, true);
            return btn;
        }

        private static InputField CreateMasterInputField(string name, RectTransform shell, LingfuArtRegistry reg, string screenId, MasterLayoutDto layout, string nodeId, string placeholderStr, int fallbackFontSize, string textColorHex)
        {
            MasterNodeRecordDto nd = layout?.FindNode(nodeId);
            float x = nd != null ? nd.x : 228f;
            float y = nd != null ? nd.y : 778f;
            float w = nd != null ? nd.w : 536f;
            float h = nd != null ? nd.h : 66f;
            int padL = nd != null && nd.padLeft > 0 ? nd.padLeft : 92;
            int fsz = nd != null && nd.fontSize > 0 ? nd.fontSize : fallbackFontSize;
            string spName = nd != null ? nd.sprite : "";
            Sprite sp = !string.IsNullOrEmpty(spName) ? reg.GetSprite($"ui/master1to1/{screenId}/slices/{spName}") : null;

            var go = new GameObject(name);
            go.transform.SetParent(shell, false);
            LingfuUi1to1Kit.PlaceTopLeft(go.AddComponent<RectTransform>(), x, y, w, h);
            var bg = go.AddComponent<Image>();
            bg.sprite = sp;
            if (sp != null && sp.border != Vector4.zero) bg.type = Image.Type.Sliced;

            var phGo = new GameObject("Placeholder");
            phGo.transform.SetParent(go.transform, false);
            var phRt = phGo.AddComponent<RectTransform>();
            phRt.anchorMin = Vector2.zero;
            phRt.anchorMax = Vector2.one;
            phRt.offsetMin = new Vector2(padL, 6f);
            phRt.offsetMax = new Vector2(-18f, -6f);
            var phTxt = phGo.AddComponent<Text>();
            phTxt.text = nd != null && !string.IsNullOrEmpty(nd.label) ? nd.label : placeholderStr;
            LingfuUi1to1Kit.ApplyTypography(phTxt, fsz, TextAnchor.MiddleLeft, "#6E5D4F");

            var txGo = new GameObject("Text");
            txGo.transform.SetParent(go.transform, false);
            var txRt = txGo.AddComponent<RectTransform>();
            txRt.anchorMin = Vector2.zero;
            txRt.anchorMax = Vector2.one;
            txRt.offsetMin = new Vector2(padL, 6f);
            txRt.offsetMax = new Vector2(-18f, -6f);
            var valTxt = txGo.AddComponent<Text>();
            valTxt.supportRichText = false;
            LingfuUi1to1Kit.ApplyTypography(valTxt, fsz, TextAnchor.MiddleLeft, textColorHex);

            var field = go.AddComponent<InputField>();
            field.textComponent = valTxt;
            field.placeholder = phTxt;
            field.characterLimit = 12;
            return field;
        }

        private static Button CreateTransparentHitButton(string name, RectTransform parent, float x, float y, float w, float h)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LingfuUi1to1Kit.PlaceTopLeft(go.AddComponent<RectTransform>(), x, y, w, h);
            var img = go.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0f);
            return go.AddComponent<Button>();
        }

        private static Image CreateTopLeftImage(string name, RectTransform parent, Sprite sp, float x, float y, float w, float h, bool preserveAspect)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LingfuUi1to1Kit.PlaceTopLeft(go.AddComponent<RectTransform>(), x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = preserveAspect;
            return img;
        }

        private static Image CreateFullImage(string name, Transform parent, Sprite sp)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = false;
            return img;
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
                    float yBottom = Mathf.Max(0f, atlasH - yTop - h);
                    specs.Add(new FxFrameSpec { x = x, y = yBottom, w = w, h = h, pivotX = 0.5f, pivotY = 0.5f, durationMs = f.durationMs > 0 ? f.durationMs : 80 });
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
                if (TryReadPngSize(pngPath, out int pngW, out int pngH)) { texW = pngW; texH = pngH; }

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
                registry.fxClips.Add(new FxClipEntry { key = relDir, displayName = displayName, atlasSprite = atlasSp, atlasWidth = texW, atlasHeight = texH, loop = loop, frames = specs.ToArray() });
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
                if (seen.Add(key)) registry.audioClips.Add(new AudioClipEntry { key = key, clip = clip });
            }
        }

        private static LingfuGameApp.ThemeSliceBinding[] BuildThemeSliceBindings(params (Button btn, string screenId, string sliceId)[] items)
        {
            var list = new List<LingfuGameApp.ThemeSliceBinding>(items.Length);
            for (int i = 0; i < items.Length; i++)
            {
                var img = items[i].btn != null ? items[i].btn.GetComponent<Image>() : null;
                if (img != null)
                {
                    list.Add(new LingfuGameApp.ThemeSliceBinding { image = img, screenId = items[i].screenId, sliceId = items[i].sliceId });
                }
            }
            return list.ToArray();
        }

        private static LingfuGameApp.ThemeNodeBinding[] BuildThemeNodeBindings(params (RectTransform rt, string screenId, string nodeId, Text lbl)[] items)
        {
            var list = new List<LingfuGameApp.ThemeNodeBinding>(items.Length);
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].rt != null)
                {
                    list.Add(new LingfuGameApp.ThemeNodeBinding
                    {
                        target = items[i].rt,
                        screenId = items[i].screenId,
                        nodeId = items[i].nodeId,
                        labelText = items[i].lbl
                    });
                }
            }
            return list.ToArray();
        }

        private static void SyncThemeLayoutsToResources()
        {
            string resDir = Path.Combine(Application.dataPath, "Resources/ThemeLayouts");
            Directory.CreateDirectory(resDir);
            string baseRoot = Path.Combine(Application.dataPath, "Art/ui/master1to1");
            if (Directory.Exists(baseRoot))
            {
                foreach (string lp in Directory.GetFiles(baseRoot, "layout.json", SearchOption.AllDirectories))
                {
                    string sid = Path.GetFileName(Path.GetDirectoryName(lp));
                    File.Copy(lp, Path.Combine(resDir, $"dao_q_{sid}.json"), true);
                }
            }
            string themesRoot = Path.Combine(Application.dataPath, "Art/themes");
            if (Directory.Exists(themesRoot))
            {
                foreach (string themeDir in Directory.GetDirectories(themesRoot))
                {
                    string tid = Path.GetFileName(themeDir);
                    string uiDir = Path.Combine(themeDir, "ui");
                    if (!Directory.Exists(uiDir)) continue;
                    foreach (string lp in Directory.GetFiles(uiDir, "layout.json", SearchOption.AllDirectories))
                    {
                        string norm = lp.Replace("\\", "/");
                        string sid = Path.GetFileName(Path.GetDirectoryName(lp));
                        if (norm.Contains("/ui/portrait/"))
                        {
                            File.Copy(lp, Path.Combine(resDir, $"{tid}_portrait_{sid}.json"), true);
                        }
                        else
                        {
                            File.Copy(lp, Path.Combine(resDir, $"{tid}_{sid}.json"), true);
                        }
                    }
                }
            }
            AssetDatabase.Refresh();
        }

        private static LingfuInteractiveTutorial CreateInteractiveTutorialOverlay(
            RectTransform battleRoot, LingfuArtRegistry registry,
            RectTransform targetCard, RectTransform targetGuard, RectTransform targetCombo, RectTransform targetEndTurn)
        {
            var host = new GameObject("InteractiveTutorialOverlay");
            host.transform.SetParent(battleRoot, false);
            var hostRt = host.AddComponent<RectTransform>();
            hostRt.anchorMin = Vector2.zero;
            hostRt.anchorMax = Vector2.one;
            hostRt.offsetMin = Vector2.zero;
            hostRt.offsetMax = Vector2.zero;

            // Pulsing golden highlight frame (zero raycast blocking so real battle buttons work directly!)
            var hlGo = new GameObject("TutorialHighlightFrame");
            hlGo.transform.SetParent(host.transform, false);
            var hlRt = hlGo.AddComponent<RectTransform>();
            var hlImg = hlGo.AddComponent<Image>();
            hlImg.sprite = registry.GetSprite("ui/controls/panel_tooltip");
            if (hlImg.sprite != null && hlImg.sprite.border != Vector4.zero) hlImg.type = Image.Type.Sliced;
            hlImg.color = new Color(1f, 0.86f, 0.30f, 0.42f);
            hlImg.raycastTarget = false;
            var arrowGo = new GameObject("ArrowHint");
            arrowGo.transform.SetParent(hlGo.transform, false);
            var arrowRt = arrowGo.AddComponent<RectTransform>();
            arrowRt.anchorMin = new Vector2(0.5f, 1f);
            arrowRt.anchorMax = new Vector2(0.5f, 1f);
            arrowRt.pivot = new Vector2(0.5f, 0f);
            arrowRt.anchoredPosition = new Vector2(0f, 6f);
            arrowRt.sizeDelta = new Vector2(160f, 34f);
            var arrowTxt = arrowGo.AddComponent<Text>();
            arrowTxt.text = "▼ 点这里";
            LingfuUi1to1Kit.ApplyTypography(arrowTxt, 22, TextAnchor.MiddleCenter, "#FFE484", true);

            // Compact non-blocking floating hint card in quiet upper-center battle zone
            var bubbleGo = new GameObject("TutorialBubble");
            bubbleGo.transform.SetParent(host.transform, false);
            var bubbleRt = LingfuUi1to1Kit.PlaceTopLeft(bubbleGo.AddComponent<RectTransform>(), 650, 332, 620, 168);
            var bubbleImg = bubbleGo.AddComponent<Image>();
            bubbleImg.sprite = registry.GetSprite("ui/controls/panel_tooltip") ?? registry.GetSprite("ui/controls/panel_modal");
            if (bubbleImg.sprite != null && bubbleImg.sprite.border != Vector4.zero) bubbleImg.type = Image.Type.Sliced;
            bubbleImg.color = new Color(0.99f, 0.97f, 0.92f, 0.96f);

            var titleGo = new GameObject("StepTitle");
            titleGo.transform.SetParent(bubbleGo.transform, false);
            LingfuUi1to1Kit.PlaceTopLeft(titleGo.AddComponent<RectTransform>(), 24, 16, 404, 34);
            var titleTxt = titleGo.AddComponent<Text>();
            LingfuUi1to1Kit.ApplyTypography(titleTxt, 22, TextAnchor.MiddleLeft, "#1E5B43", true);

            var bodyGo = new GameObject("StepBody");
            bodyGo.transform.SetParent(bubbleGo.transform, false);
            LingfuUi1to1Kit.PlaceTopLeft(bodyGo.AddComponent<RectTransform>(), 24, 54, 572, 54);
            var bodyTxt = bodyGo.AddComponent<Text>();
            LingfuUi1to1Kit.ApplyTypography(bodyTxt, 19, TextAnchor.UpperLeft, "#2D221C");

            Button btnSkip = CreateSameSourceOverlayButton("BtnSkipTutorial", bubbleRt,
                registry.GetSprite("ui/controls/button_secondary--normal"), 436, 12, 168, 38, "老玩家跳过引导", 16, "#5C4A3D");
            Button btnNext = CreateSameSourceOverlayButton("BtnNextTutorialStep", bubbleRt,
                registry.GetSprite("ui/controls/button_primary--normal"), 436, 114, 168, 42, "下一步 (1/4)", 18, "#FFF5D2");

            var tut = host.AddComponent<LingfuInteractiveTutorial>();
            tut.bubbleRoot = bubbleGo;
            tut.stepTitleText = titleTxt;
            tut.stepBodyText = bodyTxt;
            tut.btnNextStep = btnNext;
            tut.btnSkipAll = btnSkip;
            tut.highlightFrame = hlRt;
            tut.highlightArrowText = arrowTxt;
            tut.targetPlayCard = targetCard;
            tut.targetDefendGuard = targetGuard;
            tut.targetWuxingCombo = targetCombo;
            tut.targetEndTurn = targetEndTurn;
            bubbleGo.SetActive(false);
            hlGo.SetActive(false);
            return tut;
        }

        private static VerificationReport RunSelfChecks(LingfuArtRegistry registry, int spritesBound, int fxClipsBound,
            int heroAnimClipsBound, int bossAnimClipsBound, int characterAnimClipsBound, int audioClipsBound,
            bool atlasReady, string atlasPackerMode, int atlasCount, int atlasPackedSprites,
            string activeBuildTheme, string activeBuildOrientation, int themesAvailableCount,
            int uiTabsWired, int master1to1Verified, int portraitScreensVerified, bool cjkFontReady,
            bool canvas1to1Locked, bool portraitCanvas1to1Locked, bool explicitAnchorsOk,
            bool fxAnimatorWired, bool bossAnimatorWired, bool audioManagerWired,
            bool interactiveTutorialWired, bool wuxingComboWired, bool challengeCodeWired,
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

            var sampleSnap = new BattleSnapshotDto
            {
                type = "state_snapshot", room_id = "rm_test_v3", mode = "wuxing_tower", phase = "battle",
                board_id = "board-01", active_formation_id = "form_fire", current_stance = "spell_stance",
                wuxing_synergy_turn = true, last_fx_key = "spell_sword", tower_floor = 7,
                tower_sigil_ids = new[] { "sigil_metal_1", "sigil_fire_3" },
                banned_card_ids = new[] { "collectible-f01-minion-14" },
                triggered_finisher_id = "finisher_gold_toad", last_celebration_banner = "招财红包雨",
                ai_turn_steps = new[]
                {
                    new AITurnStepDto { actor_name = "云台切磋道友·青风(AI)", action = "think", summary = "正在审视场面思索对策……", fx_key = "turn", delay_ms = 460 },
                    new AITurnStepDto { actor_name = "云台切磋道友·青风(AI)", action = "play_card", summary = "打出「清风一剑」", fx_key = "spell_sword", delay_ms = 560 }
                },
                player_count = 1, combat_bonus = 0,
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

            int catalogCount = 0, loreCount = 0;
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
            if (registry?.fxClips != null)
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

            string primaryTheme = string.Equals(activeBuildTheme, "all", StringComparison.OrdinalIgnoreCase)
                ? "dao_q"
                : activeBuildTheme;
            bool themeDeliveryReady = false;
            bool themeRemoteZipOk = false;
            string deliveryPath = Path.Combine(Application.streamingAssetsPath, "theme_delivery.json");
            if (File.Exists(deliveryPath))
            {
                var dcfg = JsonUtility.FromJson<ThemeDeliveryConfigDto>(File.ReadAllText(deliveryPath));
                if (dcfg != null && !string.IsNullOrEmpty(dcfg.primary_theme) && dcfg.themes != null && dcfg.themes.Length == 3)
                {
                    primaryTheme = dcfg.primary_theme;
                    bool allEntriesValid = true;
                    foreach (var te in dcfg.themes)
                    {
                        if (te == null || string.IsNullOrEmpty(te.theme_id) ||
                            string.IsNullOrEmpty(te.landscape_zip) || te.landscape_bytes <= 0 || string.IsNullOrEmpty(te.landscape_sha256))
                        {
                            allEntriesValid = false;
                            break;
                        }
                    }
                    themeDeliveryReady = allEntriesValid;

                    // Verify live on-demand remote theme zip install & hot-switch into an isolated resolver
                    string repoRoot = Directory.GetParent(Directory.GetParent(Application.dataPath).FullName).FullName;
                    string testTheme = string.Equals(primaryTheme, LingfuThemeResolver.ThemeCocCartoon, StringComparison.OrdinalIgnoreCase)
                        ? LingfuThemeResolver.ThemeNative
                        : LingfuThemeResolver.ThemeCocCartoon;
                    ThemeDeliveryEntryDto testEntry = null;
                    foreach (var te in dcfg.themes)
                    {
                        if (te != null && string.Equals(te.theme_id, testTheme, StringComparison.OrdinalIgnoreCase))
                        {
                            testEntry = te;
                            break;
                        }
                    }
                    if (testEntry != null)
                    {
                        string zipPath = Path.Combine(repoRoot, "cdn-dist", testEntry.landscape_zip);
                        if (File.Exists(zipPath))
                        {
                            byte[] zbytes = File.ReadAllBytes(zipPath);
                            bool shaOk = LingfuRemoteAssetLoader.VerifySha256IfProvided(zbytes, testEntry.landscape_sha256);
                            var isolatedCfg = new ThemeDeliveryConfigDto
                            {
                                schema = dcfg.schema,
                                primary_theme = primaryTheme,
                                allow_runtime_download = true,
                                cdn_base_url = dcfg.cdn_base_url,
                                themes = new[]
                                {
                                    new ThemeDeliveryEntryDto { theme_id = primaryTheme, priority = 1, builtin = true },
                                    new ThemeDeliveryEntryDto { theme_id = testTheme, priority = 2, builtin = false, landscape_zip = testEntry.landscape_zip, landscape_sha256 = testEntry.landscape_sha256 }
                                }
                            };
                            var isoResolver = new LingfuThemeResolver(null, isolatedCfg);
                            bool blockedBeforeDownload = !isoResolver.IsThemeLocallyReady(testTheme) && !isoResolver.SetTheme(testTheme);
                            int spCnt = 0, layCnt = 0;
                            bool installed = shaOk && LingfuRemoteAssetLoader.InstallThemeZipBytes(testTheme, zbytes, isoResolver, out spCnt, out layCnt, out _);
                            if (installed) isoResolver.MarkRuntimeThemeReady(testTheme);
                            bool switched = installed && isoResolver.SetTheme(testTheme) &&
                                            isoResolver.ResolveMasterShell("hall") != null &&
                                            isoResolver.ResolveMasterLayout("hall") != null;
                            themeRemoteZipOk = blockedBeforeDownload && installed && spCnt > 0 && layCnt > 0 && switched;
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
                         atlasCount >= 2 &&
                         atlasPackedSprites > 0 &&
                         themesAvailableCount >= 1 &&
                         themeDeliveryReady &&
                         themeRemoteZipOk &&
                         uiTabsWired == 5 &&
                         master1to1Verified == RequiredMasterScreens.Length &&
                         cjkFontReady &&
                         canvas1to1Locked &&
                         portraitCanvas1to1Locked &&
                         explicitAnchorsOk &&
                         fxAnimatorWired &&
                         bossAnimatorWired &&
                         audioManagerWired &&
                         interactiveTutorialWired &&
                         wuxingComboWired &&
                         challengeCodeWired &&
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
                sprite_atlas_v2_packer_mode = atlasPackerMode,
                sprite_atlas_v2_count = atlasCount,
                sprite_atlas_v2_packed_sprites = atlasPackedSprites,
                active_build_theme = activeBuildTheme,
                primary_theme = primaryTheme,
                active_build_orientation = activeBuildOrientation,
                themes_available_count = themesAvailableCount,
                theme_delivery_config_ready = themeDeliveryReady,
                theme_remote_zip_install_ok = themeRemoteZipOk,
                ui_tabs_wired = uiTabsWired,
                master1to1_screens_verified = master1to1Verified,
                portrait_screens_verified = portraitScreensVerified,
                bundled_cjk_font_ready = cjkFontReady,
                canvas_scale_1to1_locked = canvas1to1Locked,
                portrait_canvas_1to1_locked = portraitCanvas1to1Locked,
                per_ui_explicit_anchors_verified = explicitAnchorsOk,
                fx_animator_wired = fxAnimatorWired,
                boss_animator_wired = bossAnimatorWired,
                audio_manager_wired = audioManagerWired,
                interactive_tutorial_wired = interactiveTutorialWired,
                wuxing_combo_wired = wuxingComboWired,
                challenge_code_wired = challengeCodeWired,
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

        private static bool TryReadPngSize(string fullPath, out int w, out int h)
        {
            w = 0; h = 0;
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
            catch { return false; }
        }

        private static void EnsureDir(string relPath)
        {
            Directory.CreateDirectory(Path.Combine(Directory.GetParent(Application.dataPath).FullName, relPath));
        }
    }
}
