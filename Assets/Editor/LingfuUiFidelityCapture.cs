using System;
using System.IO;
using Lingfu.Art;
using Lingfu.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lingfu.Editor
{
    /// <summary>
    /// Xuanming Stage C 1:1 native 1920x1080 offscreen fidelity capture utility.
    /// Captures all 9 dao_q screens + coc_cartoon & native theme switches + 45s interactive tutorial
    /// at exact native resolution for pixel-level visual QA comparison against approved masters.
    /// </summary>
    public static class LingfuUiFidelityCapture
    {
        private const string MainScenePath = "Assets/Scenes/LingfuMain.unity";
        private const int CaptureWidth = 1920;
        private const int CaptureHeight = 1080;

        [MenuItem("灵符对弈/2. 1:1 离屏视觉还原截屏校验 (1920x1080)")]
        public static void CaptureAllFromMenu() => CaptureAllInternal();

        public static void CaptureAllFromCli()
        {
            try
            {
                LingfuSceneBuilder.BuildSceneForFidelityCapture();
                CaptureAllInternal();
                Debug.Log("[LingfuUiFidelityCapture] Rebuild + All native 1920x1080 captures SUCCEEDED.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[LingfuUiFidelityCapture] CaptureAllFromCli FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void CaptureAllInternal()
        {
            if (!File.Exists(Path.Combine(Directory.GetParent(Application.dataPath).FullName, MainScenePath)))
            {
                LingfuSceneBuilder.BuildAllFromMenu();
            }
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            var cam = Camera.main;
            var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            var app = UnityEngine.Object.FindAnyObjectByType<LingfuGameApp>();
            if (cam == null || canvas == null || app == null)
            {
                throw new Exception("Missing MainCamera, MainCanvas, or LingfuGameApp in LingfuMain.unity");
            }

            string outDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "IntegrationReports/fidelity");
            Directory.CreateDirectory(outDir);

            RenderMode prevMode = canvas.renderMode;
            Camera prevWorldCam = canvas.worldCamera;
            float prevPlane = canvas.planeDistance;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;

            var resolver = new LingfuThemeResolver(app.artRegistry);
            void ApplyTheme(string themeId)
            {
                if (!resolver.IsThemeAvailable(themeId)) return;
                resolver.SetTheme(themeId);
                if (app.hallShellImage != null) { var sp = resolver.ResolveMasterShell("hall"); if (sp != null) app.hallShellImage.sprite = sp; }
                if (app.battleHudShellImage != null) { var sp = resolver.ResolveMasterShell("battle_hud"); if (sp != null) app.battleHudShellImage.sprite = sp; }
                if (app.modesShellImage != null) { var sp = resolver.ResolveMasterShell("modes"); if (sp != null) app.modesShellImage.sprite = sp; }
                if (app.themeSliceBindings != null)
                {
                    foreach (var b in app.themeSliceBindings)
                    {
                        if (b.image == null) continue;
                        var sp = resolver.ResolveMasterSlice(b.screenId, b.sliceId, b.portrait);
                        if (sp != null) { b.image.sprite = sp; b.image.type = sp.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple; }
                    }
                }
                if (app.themeNodeBindings != null)
                {
                    foreach (var nb in app.themeNodeBindings)
                    {
                        if (nb.target == null) continue;
                        var dto = resolver.ResolveMasterLayout(nb.screenId, nb.portrait);
                        var nd = dto?.FindNode(nb.nodeId);
                        if (nd == null) continue;
                        LingfuUi1to1Kit.PlaceWithExplicitAnchor(nb.target, dto, nd);
                        if (nb.labelText != null && !string.IsNullOrEmpty(nd.colorHex) && ColorUtility.TryParseHtmlString(nd.colorHex, out Color tc)) nb.labelText.color = tc;
                    }
                }
                if (app.btnHallThemeSwitch != null)
                {
                    var lbl = app.btnHallThemeSwitch.GetComponentInChildren<UnityEngine.UI.Text>();
                    if (lbl != null)
                    {
                        string sn = themeId == LingfuThemeResolver.ThemeCocCartoon ? "欧美卡通" : (themeId == LingfuThemeResolver.ThemeNative ? "青瓷星澜" : "道家Q版");
                        lbl.text = $"画风:{sn}";
                    }
                }
                if (app.btnPortraitThemeSwitch != null)
                {
                    var lbl = app.btnPortraitThemeSwitch.GetComponentInChildren<UnityEngine.UI.Text>();
                    if (lbl != null)
                    {
                        string sn = themeId == LingfuThemeResolver.ThemeCocCartoon ? "欧美卡通" : (themeId == LingfuThemeResolver.ThemeNative ? "青瓷星澜" : "道家Q版");
                        lbl.text = $"画风:{sn}";
                    }
                }
                if (app.portraitHallShellImage != null) { var sp = resolver.ResolveMasterShell("hall", portrait: true); if (sp != null) app.portraitHallShellImage.sprite = sp; }
                if (app.portraitBattleHudShellImage != null) { var sp = resolver.ResolveMasterShell("battle_hud", portrait: true); if (sp != null) app.portraitBattleHudShellImage.sprite = sp; }
                if (app.portraitModesShellImage != null) { var sp = resolver.ResolveMasterShell("modes", portrait: true); if (sp != null) app.portraitModesShellImage.sprite = sp; }
            }

            try
            {
                if (app.orientationController != null) app.orientationController.SetPortrait(false, manualOverride: true);
                ApplyTheme(LingfuThemeResolver.ThemeDaoQ);
                app.interactiveTutorial?.HideVisuals();

                SetVisualState(app, showHall: true, modalIndex: -1, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "01_hall_1920x1080.png"), CaptureWidth, CaptureHeight);

                SetVisualState(app, showHall: false, modalIndex: -1, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "02_battle_hud_1920x1080.png"), CaptureWidth, CaptureHeight);

                // Capture live 45s non-blocking interactive tutorial overlay on battle HUD
                app.interactiveTutorial?.ForceShowStepForCapture(0);
                CapturePng(cam, Path.Combine(outDir, "16_tutorial_45s_1920x1080.png"), CaptureWidth, CaptureHeight);
                app.interactiveTutorial?.HideVisuals();

                SetVisualState(app, showHall: true, modalIndex: 1, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "03_collection_1920x1080.png"), CaptureWidth, CaptureHeight);

                SetVisualState(app, showHall: true, modalIndex: 2, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "04_tower_1920x1080.png"), CaptureWidth, CaptureHeight);

                SetVisualState(app, showHall: true, modalIndex: 3, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "05_fairshop_1920x1080.png"), CaptureWidth, CaptureHeight);

                SetVisualState(app, showHall: true, modalIndex: 4, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "06_social_1920x1080.png"), CaptureWidth, CaptureHeight);

                SetVisualState(app, showHall: false, modalIndex: -1, showResult: true, showModes: false, showDraft: false);
                CapturePng(cam, Path.Combine(outDir, "07_result_1920x1080.png"), CaptureWidth, CaptureHeight);

                SetVisualState(app, showHall: true, modalIndex: -1, showResult: false, showModes: true, showDraft: false);
                CapturePng(cam, Path.Combine(outDir, "08_modes_1920x1080.png"), CaptureWidth, CaptureHeight);

                SetVisualState(app, showHall: true, modalIndex: -1, showResult: false, showModes: false, showDraft: true);
                CapturePng(cam, Path.Combine(outDir, "09_draft_pick_1920x1080.png"), CaptureWidth, CaptureHeight);

                // Multi-Theme Landscape Captures (coc_cartoon + native)
                if (resolver.IsThemeAvailable(LingfuThemeResolver.ThemeCocCartoon))
                {
                    ApplyTheme(LingfuThemeResolver.ThemeCocCartoon);
                    SetVisualState(app, showHall: true, modalIndex: -1, showResult: false);
                    CapturePng(cam, Path.Combine(outDir, "10_coc_hall_1920x1080.png"), CaptureWidth, CaptureHeight);
                    SetVisualState(app, showHall: false, modalIndex: -1, showResult: false);
                    CapturePng(cam, Path.Combine(outDir, "11_coc_battle_hud_1920x1080.png"), CaptureWidth, CaptureHeight);
                    SetVisualState(app, showHall: true, modalIndex: -1, showResult: false, showModes: true);
                    CapturePng(cam, Path.Combine(outDir, "12_coc_modes_1920x1080.png"), CaptureWidth, CaptureHeight);
                }
                if (resolver.IsThemeAvailable(LingfuThemeResolver.ThemeNative))
                {
                    ApplyTheme(LingfuThemeResolver.ThemeNative);
                    SetVisualState(app, showHall: true, modalIndex: -1, showResult: false);
                    CapturePng(cam, Path.Combine(outDir, "13_native_hall_1920x1080.png"), CaptureWidth, CaptureHeight);
                    SetVisualState(app, showHall: false, modalIndex: -1, showResult: false);
                    CapturePng(cam, Path.Combine(outDir, "14_native_battle_hud_1920x1080.png"), CaptureWidth, CaptureHeight);
                    SetVisualState(app, showHall: true, modalIndex: -1, showResult: false, showModes: true);
                    CapturePng(cam, Path.Combine(outDir, "15_native_modes_1920x1080.png"), CaptureWidth, CaptureHeight);
                }

                // =========================================================================
                // NATIVE PORTRAIT 1080x1920 CAPTURES (Dedicated PortraitCanvas across 3 themes!)
                // =========================================================================
                var pCanvas = app.orientationController != null && app.orientationController.portraitCanvasRoot != null
                    ? app.orientationController.portraitCanvasRoot.GetComponent<Canvas>()
                    : null;
                if (pCanvas != null)
                {
                    RenderMode pPrevMode = pCanvas.renderMode;
                    Camera pPrevCam = pCanvas.worldCamera;
                    float pPrevPlane = pCanvas.planeDistance;
                    app.orientationController.SetPortrait(true, manualOverride: true);
                    pCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                    pCanvas.worldCamera = cam;
                    pCanvas.planeDistance = 10f;
                    try
                    {
                        if (app.artRegistry.ContainsKey("themes/dao_q/ui/portrait/hall/shell_empty"))
                        {
                            ApplyTheme(LingfuThemeResolver.ThemeDaoQ);
                            SetPortraitState(app, showHall: true, showModes: false);
                            CapturePng(cam, Path.Combine(outDir, "17_portrait_dao_hall_1080x1920.png"), 1080, 1920);
                            SetPortraitState(app, showHall: false, showModes: false);
                            CapturePng(cam, Path.Combine(outDir, "18_portrait_dao_battle_1080x1920.png"), 1080, 1920);
                            if (app.artRegistry.ContainsKey("themes/dao_q/ui/portrait/modes/shell_empty"))
                            {
                                SetPortraitState(app, showHall: true, showModes: true);
                                CapturePng(cam, Path.Combine(outDir, "19_portrait_dao_modes_1080x1920.png"), 1080, 1920);
                            }
                        }
                        if (app.artRegistry.ContainsKey("themes/coc_cartoon/ui/portrait/hall/shell_empty"))
                        {
                            ApplyTheme(LingfuThemeResolver.ThemeCocCartoon);
                            SetPortraitState(app, showHall: true, showModes: false);
                            CapturePng(cam, Path.Combine(outDir, "20_portrait_coc_hall_1080x1920.png"), 1080, 1920);
                            if (app.artRegistry.ContainsKey("themes/coc_cartoon/ui/portrait/battle_hud/shell_empty"))
                            {
                                SetPortraitState(app, showHall: false, showModes: false);
                                CapturePng(cam, Path.Combine(outDir, "21_portrait_coc_battle_1080x1920.png"), 1080, 1920);
                            }
                        }
                        if (app.artRegistry.ContainsKey("themes/native/ui/portrait/hall/shell_empty"))
                        {
                            ApplyTheme(LingfuThemeResolver.ThemeNative);
                            SetPortraitState(app, showHall: true, showModes: false);
                            CapturePng(cam, Path.Combine(outDir, "22_portrait_native_hall_1080x1920.png"), 1080, 1920);
                            if (app.artRegistry.ContainsKey("themes/native/ui/portrait/battle_hud/shell_empty"))
                            {
                                SetPortraitState(app, showHall: false, showModes: false);
                                CapturePng(cam, Path.Combine(outDir, "23_portrait_native_battle_1080x1920.png"), 1080, 1920);
                            }
                        }
                    }
                    finally
                    {
                        pCanvas.renderMode = pPrevMode;
                        pCanvas.worldCamera = pPrevCam;
                        pCanvas.planeDistance = pPrevPlane;
                        SetPortraitState(app, showHall: true, showModes: false);
                        app.orientationController.SetPortrait(false, manualOverride: false);
                    }
                }

                // Restore default startup state (dao_q Landscape Hall visible)
                ApplyTheme(LingfuThemeResolver.ThemeDaoQ);
                SetVisualState(app, showHall: true, modalIndex: -1, showResult: false, showModes: false, showDraft: false);
            }
            finally
            {
                canvas.renderMode = prevMode;
                canvas.worldCamera = prevWorldCam;
                canvas.planeDistance = prevPlane;
            }
        }

        private static void SetPortraitState(LingfuGameApp app, bool showHall, bool showModes)
        {
            if (app.portraitHallRootPanel != null) app.portraitHallRootPanel.SetActive(showHall);
            if (app.portraitModesModalPanel != null) app.portraitModesModalPanel.SetActive(showModes);
            Canvas.ForceUpdateCanvases();
        }

        private static void SetVisualState(LingfuGameApp app, bool showHall, int modalIndex, bool showResult, bool showModes = false, bool showDraft = false)
        {
            if (app.hallRootPanel != null) app.hallRootPanel.SetActive(showHall);
            if (app.tabPanels != null)
            {
                for (int i = 0; i < app.tabPanels.Length; i++)
                {
                    if (app.tabPanels[i] != null) app.tabPanels[i].SetActive(i == modalIndex);
                }
            }
            if (app.resultModalPanel != null) app.resultModalPanel.SetActive(showResult);
            if (app.modesModalPanel != null) app.modesModalPanel.SetActive(showModes);
            if (app.draftModalPanel != null) app.draftModalPanel.SetActive(showDraft);
            Canvas.ForceUpdateCanvases();
        }

        private static void CapturePng(Camera cam, string filePath, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            rt.Create();
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = cam.targetTexture;
            try
            {
                cam.targetTexture = rt;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
