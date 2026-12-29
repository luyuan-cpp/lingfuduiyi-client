using System;
using System.IO;
using Lingfu.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lingfu.Editor
{
    /// <summary>
    /// Xuanming Stage C 1:1 native 1920x1080 offscreen fidelity capture utility.
    /// Captures Hall, Battle HUD, Collection, Tower, FairShop, Social, and Result screens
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
                Debug.Log("[LingfuUiFidelityCapture] Rebuild + All 7 native 1920x1080 captures SUCCEEDED.");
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

            try
            {
                SetVisualState(app, showHall: true, modalIndex: -1, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "01_hall_1920x1080.png"));

                SetVisualState(app, showHall: false, modalIndex: -1, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "02_battle_hud_1920x1080.png"));

                SetVisualState(app, showHall: true, modalIndex: 1, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "03_collection_1920x1080.png"));

                SetVisualState(app, showHall: true, modalIndex: 2, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "04_tower_1920x1080.png"));

                SetVisualState(app, showHall: true, modalIndex: 3, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "05_fairshop_1920x1080.png"));

                SetVisualState(app, showHall: true, modalIndex: 4, showResult: false);
                CapturePng(cam, Path.Combine(outDir, "06_social_1920x1080.png"));

                SetVisualState(app, showHall: false, modalIndex: -1, showResult: true, showModes: false, showDraft: false);
                CapturePng(cam, Path.Combine(outDir, "07_result_1920x1080.png"));

                SetVisualState(app, showHall: true, modalIndex: -1, showResult: false, showModes: true, showDraft: false);
                CapturePng(cam, Path.Combine(outDir, "08_modes_1920x1080.png"));

                SetVisualState(app, showHall: true, modalIndex: -1, showResult: false, showModes: false, showDraft: true);
                CapturePng(cam, Path.Combine(outDir, "09_draft_pick_1920x1080.png"));

                // Restore default startup state (Hall visible)
                SetVisualState(app, showHall: true, modalIndex: -1, showResult: false, showModes: false, showDraft: false);
            }
            finally
            {
                canvas.renderMode = prevMode;
                canvas.worldCamera = prevWorldCam;
                canvas.planeDistance = prevPlane;
            }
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

        private static void CapturePng(Camera cam, string filePath)
        {
            var rt = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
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
                var tex = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0);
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
