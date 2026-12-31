using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Lingfu.Art;
using Lingfu.InputSystemBridge;
using Lingfu.Network;
using Lingfu.Platform;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace Lingfu.Gameplay
{
    /// <summary>
    /// 《灵符对弈》全栈跨端客户端主控（v3 完整 5 页签交互 + 31 套逐帧 FX 播放器）：
    /// - 绑定 3 大运行时底座 + Console 预留 + IPlatformService 统一接口（0 数值良心守卫）
    /// - 5 大页签：对弈棋盘 / 收藏构筑 / 幻境教学 / 良心阁开包 / 社交榜单
    /// - 实时驱动 1-5 人弹性秘境共斗、1v1 PvP、公平轮换《灵侍·法术易势》《护卫救援》与 10 层《五行幻境》
    /// </summary>
    public sealed class LingfuGameApp : MonoBehaviour
    {
        [Header("Core Services")]
        public LingfuArtRegistry artRegistry;
        public LingfuNetworkClient networkClient;
        public LingfuRemoteAssetLoader remoteLoader;
        public LingfuUnifiedInputController inputController;
        public LingfuSpriteSheetAnimator fxAnimator;
        public LingfuSpriteSheetAnimator heroAnimator;
        public LingfuSpriteSheetAnimator bossAnimator;
        public LingfuAudioManager audioManager;
        public LingfuGameFeelController gameFeel;
        public LingfuInteractiveTutorial interactiveTutorial;
        public LingfuOrientationController orientationController;

        [Header("5-Tab Navigation & 1:1 Hall / Modal Chrome")]
        public GameObject hallRootPanel;
        public GameObject portraitHallRootPanel;
        public GameObject portraitModesModalPanel;
        public Image hallShellImage;
        public Image battleHudShellImage;
        public Image modesShellImage;
        public Image portraitHallShellImage;
        public Image portraitBattleHudShellImage;
        public Image portraitModesShellImage;
        public Button btnHallThemeSwitch;
        public Button btnPortraitThemeSwitch;
        public Button btnToggleOrientationLandscape;
        public Button btnToggleOrientationPortrait;
        public ThemeSliceBinding[] themeSliceBindings;
        public ThemeNodeBinding[] themeNodeBindings;
        public Text hallPlayerNameText;

        [Serializable]
        public struct ThemeSliceBinding
        {
            public Image image;
            public string screenId;
            public string sliceId;
            public bool portrait;
        }

        [Serializable]
        public struct ThemeNodeBinding
        {
            public RectTransform target;
            public string screenId;
            public string nodeId;
            public Text labelText;
            public bool portrait;
        }
        public Text hallPlayerSubText;
        public Button btnHallEnterBattle;
        public Button btnHallCollection;
        public Button btnHallTower;
        public Button btnHallFairShop;
        public Button btnHallModes;
        public Button btnHallTutorial;
        public Button btnHallFriends;
        public Button btnHallMail;
        public Button btnHallRank;
        public Button btnHallSettings;
        public Button btnReturnHall;
        public Button[] modalCloseButtons;
        public Button[] tabButtons;        // 0:对弈 1:收藏构筑 2:幻境教学 3:良心阁开包 4:社交榜单
        public GameObject[] tabPanels;     // Panel 1..4 overlay roots (Tab 0 shows live battle board)
        public Button btnToggleMute;

        [Header("Layered Board & Battle HUD (Tab 0)")]
        public Image boardBackground;
        public Image boardTable;
        public Image boardForeground;
        public Image boardProps;
        public Image heroPortraitImage;
        public Image bossPortraitImage;
        public Text headerStatusText;
        public Text telegraphBannerText;
        public Text battleLogText;
        public Text handSummaryText;
        public Text fairPlayBadgeText;
        public Text battleBossNameText;
        public Text battleBossHpText;
        public Text battleHeroHpText;
        public Text battleOppHandText;
        public Text battleOppDeckText;
        public Text battleOppManaText;
        public Text battleRelicStatText;

        [Header("Battle Interactive Buttons")]
        public Button btnStartElastic;
        public Button btnPlayCard;
        public Button btnDefendGuard;
        public Button btnVowDouble;
        public Button btnWuxingCombo;
        public Button btnHeroPower;
        public Button btnEndTurn;
        public Button btnCycleMode;
        public Button btnSwitchBoard;
        public Button btnTablePet;
        public Button btnRedPacketRain;

        [Header("Playable Hand Card Slots (up to 10 fanned ornate cards inside 1:1 hand_tray)")]
        public RectTransform handCardTray;
        public Button[] handCardButtons;
        public Image[] handCardFrameImages;
        public Image[] handCardArtImages;
        public Text[] handCardLabels;

        [Header("Tab 1: 121-Card Collection & 7-Loadout Switcher")]
        public Image collectionCardImage;
        public Image collectionFeaturedFrameImage;
        public Text collectionFeaturedLabelText;
        public Text collectionCardTitleText;
        public Text collectionCardOwnedText;
        public Text collectionCardDetailText;
        public Text collectionPageText;
        public Button[] collectionGridButtons;
        public Image[] collectionGridFrameImages;
        public Image[] collectionGridCardImages;
        public Text[] collectionGridCardLabels;
        public Button[] collectionFactionTabs;
        public Button btnCollectionPrevPage;
        public Button btnCollectionNextPage;
        public Button btnCardPrev;
        public Button btnCardNext;
        public Button btnLoadoutCycle;

        [Header("Tab 2: 10-Floor 《五行幻境》 Tower & 6-Stage Tutorial")]
        public Text towerStatusText;
        public Button btnTowerStart;
        public Button btnTowerLaunch;
        public Button btnTowerPickFirstSigil;
        public Button btnTutorialNext;
        public Button btnTowerOpenCamp;

        [Header("Tab 3: 良心阁 (0-P2W) & 免费游玩卡包开启")]
        public Image packVisualImage;
        public Text fairShopSummaryText;
        public Text fairShopJadeText;
        public Text fairShopPacksText;
        public Text fairShopDustText;
        public Button btnOpenFreePack;
        public Button btnClaimReservoir;
        public Button btnPlayFxPreview;
        public Button btnFairShopCyclePass;
        public Button btnFairShopTrial1Match;
        public Button btnFairShopGapBundle;

        [Header("Tab 4: 好友、系统邮件与论道/幻境双榜")]
        public Text socialSummaryText;
        public Text socialMailSummaryText;
        public Text[] socialRankRowTexts;
        public Text[] socialMailCardTexts;
        public Text socialStandingText;
        public Button btnClaimAllMail;
        public Button btnRefreshSocialAndRanks;

        [Header("Battle Settlement Modal (1:1 Result)")]
        public GameObject resultModalPanel;
        public Text resultTitleText;
        public Text resultDetailText;
        public Button btnResultReturnHall;
        public Button btnResultPlayAgain;
        public Button btnResultCopyChallengeCode;

        [Header("Modal 6 & 7: 6 Non-Grindy Variant Modes & Interactive Draft/Camp (1:1)")]
        public GameObject modesModalPanel;
        public Text modesBannerText;
        public Button[] modeCardButtons;
        public InputField modesShareCodeInput;
        public Button btnModesImportCode;
        public Button btnModesPlaySelected;
        public GameObject draftModalPanel;
        public Text draftStatusText;
        public Button[] draftCardButtons;
        public Image[] draftCardFrameImages;
        public Image[] draftCardArtImages;
        public Button[] draftPickButtons;
        public Button btnDraftCampAdd;
        public Button btnDraftCampRemove;
        public Button btnDraftCampRefine;
        public Button btnDraftLaunchBattle;

        [Header("Portrait (1080x1920) Action Forwarders")]
        public Button[] portraitEnterBattleButtons;
        public Button[] portraitReturnHallButtons;
        public Button[] portraitModesButtons;
        public Button[] portraitCloseModalButtons;
        public Button[] portraitDefendGuardButtons;
        public Button[] portraitEndTurnButtons;
        public Button[] portraitWuxingComboButtons;
        public Button[] portraitVowDoubleButtons;
        public Button[] portraitToggleMuteButtons;
        public Button[] portraitPlayFirstCardButtons;

        public IPlatformService Platform { get; private set; }
        public IThemeAssetResolver ThemeResolver { get; private set; }
        public ProfileResponseDto Profile { get; private set; }
        public LobbyRoomDto CurrentRoom { get; private set; }
        public BattleSnapshotDto LatestSnapshot { get; private set; }
        public int ActiveTabIndex { get; private set; }

        private static readonly string[] ModesCycle =
        {
            "coop_raid", "escort_rescue", "stance_shift", "duel_pvp",
            "draft_ghost", "async_ghost", "landlord_1v2", "duo_2v2", "blitz_sync", "puzzle_lab"
        };
        private static readonly string[] FxPreviewCycle = { "attack", "spell_sword", "spell_talisman", "spell_alchemy", "shield", "heal", "pack_open", "victory" };
        private int _modeIndex;
        private int _fxPreviewIndex;
        private string _selectedMode = "coop_raid";
        private string _selectedBoardId = "board-01";
        private string _selectedHeroId = "hero-01";
        private string _selectedBossId = "enemy-01";
        private DraftRunDto _latestDraft;
        private int _nextPuzzleIndex;
        private bool _offlineSandboxActive;
        private int _offlineTurn = 1;
        private int _offlineMana = 2;
        private int _offlineBossHp = 26;
        private int _offlineVowMultiplier = 1;
        private bool _offlineGuardActive;
        private bool _offlineBossExposed;
        private bool _draftModalIsTowerCamp;
        private int _offlineDraftRound = 1;
        private string[] _draftDisplayedOfferIds = new string[3];
        private int _passVolumeIndex;
        private int _wuxingComboCharge;
        private string _lastChallengeCode = "";
        private static readonly string[] VariantHubModes = { "draft_ghost", "async_ghost", "landlord_1v2", "duo_2v2", "blitz_sync", "puzzle_lab" };
        private static readonly string[] EverlastingPassVolumes = { "vol_01_spring", "vol_02_bamboo", "vol_03_alchemy", "vol_04_star" };

        private CardCatalogEntryDto[] _catalogCards = Array.Empty<CardCatalogEntryDto>();
        private CardCatalogEntryDto[] _filteredCards = Array.Empty<CardCatalogEntryDto>();
        private int _activeFactionTab;
        private int _catalogIndex;
        private int _loadoutSlot = 1;
        private int _nextTutorialStage = 1;
        private TowerProgressDto _latestTower;
        private string _lastPlayedSnapshotEvent = "";
        private string _lastPlayedAiStepsSig = "";
        private bool _resultModalShownForMatch;
        private Coroutine _aiPacingCoroutine;

        private void OnDisable()
        {
            if (_aiPacingCoroutine != null)
            {
                StopCoroutine(_aiPacingCoroutine);
                _aiPacingCoroutine = null;
            }
        }

        private void Awake()
        {
            Platform = PlatformServiceFactory.CreateDefault();
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.targetFrameRate = -1;
#endif
            if (artRegistry == null)
            {
                artRegistry = Resources.Load<LingfuArtRegistry>("LingfuArtRegistry");
            }
            if (artRegistry != null) artRegistry.RebuildIndex();
            ThemeResolver = new LingfuThemeResolver(artRegistry);
            ThemeResolver.OnThemeChanged += ApplyActiveThemeVisuals;
            if (fxAnimator != null && fxAnimator.artRegistry == null) fxAnimator.artRegistry = artRegistry;
            if (heroAnimator != null)
            {
                if (heroAnimator.artRegistry == null) heroAnimator.artRegistry = artRegistry;
                heroAnimator.hideTargetOnStop = false;
                heroAnimator.autoReturnClipKey = $"{_selectedHeroId}/front3q/idle";
            }
            if (bossAnimator != null)
            {
                if (bossAnimator.artRegistry == null) bossAnimator.artRegistry = artRegistry;
                bossAnimator.hideTargetOnStop = false;
                bossAnimator.autoReturnClipKey = $"{_selectedBossId}/front3q/idle";
            }
            if (audioManager != null && audioManager.artRegistry == null) audioManager.artRegistry = artRegistry;
        }

        private void Start()
        {
            if (fairPlayBadgeText != null)
            {
                fairPlayBadgeText.text = $"剑修 · 0数值公平 ({Platform.RuntimeBase})";
            }
            if (networkClient != null)
            {
                networkClient.OnSocketConnected += HandleWsConnected;
                networkClient.OnSocketMessage += HandleWsMessage;
                networkClient.OnSocketClosed += reason => SetLog("联机连接已断开：" + reason + "（按 R 一键票据重连）");
                networkClient.OnSocketError += err => SetLog("联机提示：" + err + "（可点击弹性开战进入单人离线试炼）");
            }
            if (inputController != null)
            {
                inputController.OnEndTurnRequested += OnClickEndTurn;
                inputController.OnHeroPowerRequested += OnClickHeroPower;
                inputController.OnReconnectRequested += OnClickReconnect;
                inputController.OnFireworkRequested += OnClickRedPacketRain;
            }

            // 1:1 Hall entrance navigation & modal close buttons
            if (btnHallEnterBattle != null) btnHallEnterBattle.onClick.AddListener(EnterBattleFromHall);
            if (btnHallCollection != null) btnHallCollection.onClick.AddListener(() => SelectTab(1));
            if (btnHallTower != null) btnHallTower.onClick.AddListener(() => SelectTab(2));
            if (btnHallFairShop != null) btnHallFairShop.onClick.AddListener(() => SelectTab(3));
            if (btnHallModes != null) btnHallModes.onClick.AddListener(ShowModesModal);
            if (btnHallTutorial != null) btnHallTutorial.onClick.AddListener(OnClickReplayInteractiveTutorial);
            if (btnHallFriends != null) btnHallFriends.onClick.AddListener(() => SelectTab(4));
            if (btnHallMail != null) btnHallMail.onClick.AddListener(() => SelectTab(4));
            if (btnHallRank != null) btnHallRank.onClick.AddListener(() => SelectTab(4));
            if (btnHallSettings != null) btnHallSettings.onClick.AddListener(OnClickToggleMute);
            if (btnHallThemeSwitch != null) btnHallThemeSwitch.onClick.AddListener(OnClickCycleTheme);
            if (btnPortraitThemeSwitch != null) btnPortraitThemeSwitch.onClick.AddListener(OnClickCycleTheme);
            if (btnToggleOrientationLandscape != null) btnToggleOrientationLandscape.onClick.AddListener(OnClickToggleOrientation);
            if (btnToggleOrientationPortrait != null) btnToggleOrientationPortrait.onClick.AddListener(OnClickToggleOrientation);
            WireButtons(portraitEnterBattleButtons, EnterBattleFromHall);
            WireButtons(portraitReturnHallButtons, ShowHall);
            WireButtons(portraitModesButtons, ShowModesModal);
            WireButtons(portraitCloseModalButtons, CloseAllModals);
            WireButtons(portraitDefendGuardButtons, OnClickDefendGuard);
            WireButtons(portraitEndTurnButtons, OnClickEndTurn);
            WireButtons(portraitWuxingComboButtons, OnClickWuxingComboFinisher);
            WireButtons(portraitVowDoubleButtons, OnClickVowDouble);
            WireButtons(portraitToggleMuteButtons, OnClickToggleMute);
            WireButtons(portraitPlayFirstCardButtons, OnClickPlayFirstCard);
            if (btnReturnHall != null) btnReturnHall.onClick.AddListener(ShowHall);
            if (btnResultReturnHall != null) btnResultReturnHall.onClick.AddListener(ShowHall);
            if (btnResultPlayAgain != null) btnResultPlayAgain.onClick.AddListener(() => { CloseResultModal(); OnClickCreateAndStartElasticBattle(); });
            if (btnResultCopyChallengeCode != null) btnResultCopyChallengeCode.onClick.AddListener(OnClickCopyChallengeCode);
            if (modalCloseButtons != null)
            {
                for (int i = 0; i < modalCloseButtons.Length; i++)
                {
                    if (modalCloseButtons[i] != null) modalCloseButtons[i].onClick.AddListener(CloseAllModals);
                }
            }
            if (collectionGridButtons != null)
            {
                for (int i = 0; i < collectionGridButtons.Length; i++)
                {
                    int gridIdx = i;
                    if (collectionGridButtons[i] != null)
                    {
                        collectionGridButtons[i].onClick.AddListener(() => OnClickSelectCollectionGridSlot(gridIdx));
                    }
                }
            }
            if (collectionFactionTabs != null)
            {
                for (int i = 0; i < collectionFactionTabs.Length; i++)
                {
                    int factionIdx = i;
                    if (collectionFactionTabs[i] != null)
                    {
                        collectionFactionTabs[i].onClick.AddListener(() => ApplyCollectionFactionFilter(factionIdx));
                    }
                }
            }
            if (btnCollectionPrevPage != null) btnCollectionPrevPage.onClick.AddListener(() => StepCatalog(-6));
            if (btnCollectionNextPage != null) btnCollectionNextPage.onClick.AddListener(() => StepCatalog(6));

            // Battle buttons
            if (btnStartElastic != null) btnStartElastic.onClick.AddListener(OnClickCreateAndStartElasticBattle);
            if (btnPlayCard != null && btnPlayCard != btnStartElastic) btnPlayCard.onClick.AddListener(OnClickPlayFirstCard);
            if (btnDefendGuard != null) btnDefendGuard.onClick.AddListener(OnClickDefendGuard);
            if (btnVowDouble != null) btnVowDouble.onClick.AddListener(OnClickVowDouble);
            if (btnWuxingCombo != null) btnWuxingCombo.onClick.AddListener(OnClickWuxingComboFinisher);
            if (btnHeroPower != null) btnHeroPower.onClick.AddListener(OnClickHeroPower);
            if (btnEndTurn != null) btnEndTurn.onClick.AddListener(OnClickEndTurn);
            if (btnCycleMode != null) btnCycleMode.onClick.AddListener(OnClickCycleMode);
            if (btnSwitchBoard != null) btnSwitchBoard.onClick.AddListener(OnClickCycleBoard);
            if (btnTablePet != null) btnTablePet.onClick.AddListener(OnClickTablePet);
            if (btnRedPacketRain != null) btnRedPacketRain.onClick.AddListener(OnClickRedPacketRain);

            if (handCardButtons != null)
            {
                for (int i = 0; i < handCardButtons.Length; i++)
                {
                    int slotIdx = i;
                    if (handCardButtons[i] != null)
                    {
                        handCardButtons[i].onClick.AddListener(() => OnClickPlayHandSlot(slotIdx));
                    }
                }
            }

            // Meta panel buttons
            if (btnCardPrev != null) btnCardPrev.onClick.AddListener(() => StepCatalog(-1));
            if (btnCardNext != null) btnCardNext.onClick.AddListener(() => StepCatalog(1));
            if (btnLoadoutCycle != null) btnLoadoutCycle.onClick.AddListener(OnClickCycleLoadout);
            if (btnTowerStart != null) btnTowerStart.onClick.AddListener(OnClickTowerStart);
            if (btnTowerLaunch != null) btnTowerLaunch.onClick.AddListener(OnClickTowerLaunchFloor);
            if (btnTowerPickFirstSigil != null) btnTowerPickFirstSigil.onClick.AddListener(OnClickTowerPickSigil);
            if (btnTutorialNext != null) btnTutorialNext.onClick.AddListener(OnClickCompleteNextTutorial);
            if (btnTowerOpenCamp != null) btnTowerOpenCamp.onClick.AddListener(() => ShowDraftPickModal(isTowerCamp: true));
            if (btnOpenFreePack != null) btnOpenFreePack.onClick.AddListener(OnClickOpenFreePack);
            if (btnClaimReservoir != null) btnClaimReservoir.onClick.AddListener(OnClickClaimReservoir);
            if (btnPlayFxPreview != null) btnPlayFxPreview.onClick.AddListener(OnClickCycleFxPreview);
            if (btnFairShopCyclePass != null) btnFairShopCyclePass.onClick.AddListener(OnClickCycleEverlastingPass);
            if (btnFairShopTrial1Match != null) btnFairShopTrial1Match.onClick.AddListener(OnClickStartFreeCosmeticTrial);
            if (btnFairShopGapBundle != null) btnFairShopGapBundle.onClick.AddListener(OnClickPreviewGapBundle);
            if (modeCardButtons != null)
            {
                for (int i = 0; i < modeCardButtons.Length; i++)
                {
                    int mIdx = i;
                    if (modeCardButtons[i] != null) modeCardButtons[i].onClick.AddListener(() => OnClickSelectVariantMode(mIdx));
                }
            }
            if (btnModesImportCode != null) btnModesImportCode.onClick.AddListener(OnClickModesImportShareCode);
            if (btnModesPlaySelected != null) btnModesPlaySelected.onClick.AddListener(OnClickModesPlaySelected);
            if (draftCardButtons != null)
            {
                for (int i = 0; i < draftCardButtons.Length; i++)
                {
                    int dIdx = i;
                    if (draftCardButtons[i] != null) draftCardButtons[i].onClick.AddListener(() => OnClickDraftPickSlot(dIdx));
                }
            }
            if (draftPickButtons != null)
            {
                for (int i = 0; i < draftPickButtons.Length; i++)
                {
                    int pIdx = i;
                    if (draftPickButtons[i] != null) draftPickButtons[i].onClick.AddListener(() => OnClickDraftPickSlot(pIdx));
                }
            }
            if (btnDraftCampAdd != null) btnDraftCampAdd.onClick.AddListener(() => OnClickTowerDeckAction("add_card"));
            if (btnDraftCampRemove != null) btnDraftCampRemove.onClick.AddListener(() => OnClickTowerDeckAction("remove_card"));
            if (btnDraftCampRefine != null) btnDraftCampRefine.onClick.AddListener(() => OnClickTowerDeckAction("refine_card"));
            if (btnDraftLaunchBattle != null) btnDraftLaunchBattle.onClick.AddListener(OnClickDraftLaunchButton);
            if (btnClaimAllMail != null) btnClaimAllMail.onClick.AddListener(OnClickClaimAllMail);
            if (btnRefreshSocialAndRanks != null) btnRefreshSocialAndRanks.onClick.AddListener(RefreshSocialAndLeaderboards);
            if (btnToggleMute != null) btnToggleMute.onClick.AddListener(OnClickToggleMute);

            remoteLoader?.LoadManifest(m =>
            {
                if (m != null)
                {
                    int fxCnt = artRegistry != null ? artRegistry.FxClipCount : 31;
                    int animCnt = artRegistry != null ? artRegistry.CharacterAnimClipCount : 457;
                    int audCnt = artRegistry != null ? artRegistry.AudioClipCount : 12;
                    SetLog($"CDN分包就绪：首包 {m.boot_bytes / 1024f:F1} KiB（< 4 MiB 红线），共 {m.bundles.Length} 个包 · {fxCnt}套FX + {animCnt}套角色动作 + {audCnt}首道家音画就绪。");
                }
            });
            remoteLoader?.LoadThemeDeliveryConfig(cfg =>
            {
                if (cfg != null && ThemeResolver != null)
                {
                    ThemeResolver.ApplyDeliveryConfig(cfg);
                    ApplyActiveThemeVisuals(ThemeResolver.ActiveThemeId);
                }
            });

            LoadLocalCardCatalog();
            ApplyBoardVisuals(_selectedBoardId);
            ApplyHeroAndBossPortraits(_selectedHeroId, _selectedBossId);
            if (ThemeResolver != null) ApplyActiveThemeVisuals(ThemeResolver.ActiveThemeId);
            heroAnimator?.Play($"{_selectedHeroId}/front3q/idle");
            bossAnimator?.Play($"{_selectedBossId}/front3q/idle");
            audioManager?.PlayBgm("bgm_lobby");
            RefreshOfflineHandSlots();
            if (hallRootPanel != null) ShowHall();
            else SelectTab(0);
            AutoLoginOnline();
        }

        public void ShowHall()
        {
            audioManager?.PlaySfx("sfx_button");
            CloseAllModals();
            if (hallRootPanel != null) hallRootPanel.SetActive(true);
            if (portraitHallRootPanel != null) portraitHallRootPanel.SetActive(true);
            audioManager?.PlayBgm("bgm_lobby");
            inputController?.focusNavigator?.FocusFirstActive();
        }

        public void EnterBattleFromHall()
        {
            audioManager?.PlaySfx("sfx_button");
            CloseAllModals();
            if (hallRootPanel != null) hallRootPanel.SetActive(false);
            if (portraitHallRootPanel != null) portraitHallRootPanel.SetActive(false);
            ActiveTabIndex = 0;
            if (LatestSnapshot == null && !_offlineSandboxActive)
            {
                StartOfflineSoloSandbox();
            }
            UpdateWuxingComboButtonUi();
            interactiveTutorial?.BeginIfFirstMatch();
            inputController?.focusNavigator?.FocusFirstActive();
        }

        public void OnClickToggleOrientation()
        {
            audioManager?.PlaySfx("sfx_button");
            orientationController?.ToggleOrientation();
        }

        private static void WireButtons(Button[] btns, UnityEngine.Events.UnityAction action)
        {
            if (btns == null || action == null) return;
            for (int i = 0; i < btns.Length; i++)
            {
                if (btns[i] != null) btns[i].onClick.AddListener(action);
            }
        }

        public void OnClickReplayInteractiveTutorial()
        {
            audioManager?.PlaySfx("sfx_button");
            EnterBattleFromHall();
            interactiveTutorial?.ReplayFromSettings();
            SetLog("已启动 45 秒零说教互动新手引导（右上角随时可跳过，完成后永不重复打扰）。");
        }

        public void CloseAllModals()
        {
            if (tabPanels != null)
            {
                for (int i = 0; i < tabPanels.Length; i++)
                {
                    if (tabPanels[i] != null) tabPanels[i].SetActive(false);
                }
            }
            if (modesModalPanel != null) modesModalPanel.SetActive(false);
            if (portraitModesModalPanel != null) portraitModesModalPanel.SetActive(false);
            if (draftModalPanel != null) draftModalPanel.SetActive(false);
            CloseResultModal();
            inputController?.focusNavigator?.FocusFirstActive();
        }

        public void ShowModesModal()
        {
            audioManager?.PlaySfx("sfx_button");
            CloseAllModals();
            if (modesModalPanel != null)
            {
                modesModalPanel.SetActive(true);
                if (portraitModesModalPanel != null) portraitModesModalPanel.SetActive(true);
                OnClickSelectVariantMode(0);
            }
            else
            {
                OnClickCycleMode();
                EnterBattleFromHall();
            }
            inputController?.focusNavigator?.FocusFirstActive();
        }

        public void OnClickSelectVariantMode(int variantIdx)
        {
            if (variantIdx < 0 || variantIdx >= VariantHubModes.Length) return;
            _selectedMode = VariantHubModes[variantIdx];
            string[] desc =
            {
                "已选：云游试剑·现开三选一（7胜3命 · 随时暂存 · 零门票）",
                "已选：异步真人镜像天梯（真人构筑快照 · 零等待随时停）",
                "已选：1v2 掌教斗地主（45血掌教 + 强化技能 vs 双小道联手）",
                "已选：2v2 双人组排对抗（队友互奶免误伤 · 缺位自动补拟人AI）",
                "已选：3分钟同步极速·立誓倍筹（6回合20血 · 心理倍筹翻盘）",
                "已选：残局破阵解谜工坊（6位分享码自出题 · 零体力无限重试）"
            };
            if (modesBannerText != null) modesBannerText.text = desc[variantIdx];
            SetTelegraph(desc[variantIdx]);
            audioManager?.PlaySfx("sfx_button");
        }

        public void OnClickModesImportShareCode()
        {
            string raw = modesShareCodeInput != null ? (modesShareCodeInput.text ?? "").Trim().ToUpperInvariant() : "";
            if (raw.Length == 6 && raw.StartsWith("LF"))
            {
                CloseAllModals();
                if (hallRootPanel != null) hallRootPanel.SetActive(false);
                StartOfflineSoloSandbox();
                SetTelegraph($"【同局挑衅码 {raw}】已复刻好友对局配置 · 0数值公平开战！");
                SetLog($"已导入 6 位同局挑衅码 [{raw}]，进入同配置复刻对决！");
                return;
            }
            string codeOrId = raw.Length == 6 ? raw : $"puzzle_{(_nextPuzzleIndex % 6) + 1:D2}";
            _nextPuzzleIndex = (_nextPuzzleIndex + 1) % 6;
            _selectedMode = "puzzle_lab";
            CloseAllModals();
            if (hallRootPanel != null) hallRootPanel.SetActive(false);
            OnClickLaunchPuzzle(codeOrId);
        }

        public void OnClickModesPlaySelected()
        {
            audioManager?.PlaySfx("sfx_button");
            if (_selectedMode == "draft_ghost")
            {
                ShowDraftPickModal(isTowerCamp: false);
                return;
            }
            if (_selectedMode == "puzzle_lab")
            {
                OnClickModesImportShareCode();
                return;
            }
            CloseAllModals();
            if (hallRootPanel != null) hallRootPanel.SetActive(false);
            OnClickCreateAndStartElasticBattle();
        }

        public void ShowDraftPickModal(bool isTowerCamp)
        {
            _draftModalIsTowerCamp = isTowerCamp;
            audioManager?.PlaySfx("sfx_button");
            CloseAllModals();
            if (draftModalPanel == null)
            {
                OnClickCreateAndStartElasticBattle();
                return;
            }
            draftModalPanel.SetActive(true);
            if (isTowerCamp)
            {
                RefreshDraftOfferSlotsFromIds(_latestTower?.pending_card_offers);
                if (draftStatusText != null)
                {
                    int fl = _latestTower != null ? _latestTower.current_floor : 1;
                    draftStatusText.text = $"《五行幻境》第 {fl} 层营地修牌 · 免费加牌 / 删废牌 / 精炼(-1费+1/+1) · 出塔清空0溢出";
                }
            }
            else if (Profile != null && networkClient != null)
            {
                networkClient.GetJson<DraftStateResponseDto>("/api/v1/draft/state", st =>
                {
                    if (st != null && st.ok && st.draft != null && st.draft.active)
                    {
                        _latestDraft = st.draft;
                        RefreshDraftModalFromState();
                    }
                    else
                    {
                        networkClient.PostJson<DraftStateResponseDto>("/api/v1/draft/start", new DraftStartPayload
                        {
                            mode = "draft_ghost", faction = "f01", hero_id = _selectedHeroId
                        }, started =>
                        {
                            if (started != null && started.ok && started.draft != null)
                            {
                                _latestDraft = started.draft;
                                RefreshDraftModalFromState();
                            }
                            else RefreshDraftOfferSlotsOffline();
                        }, _ => RefreshDraftOfferSlotsOffline());
                    }
                }, _ => RefreshDraftOfferSlotsOffline());
            }
            else
            {
                RefreshDraftOfferSlotsOffline();
            }
            inputController?.focusNavigator?.FocusFirstActive();
        }

        private void RefreshDraftModalFromState()
        {
            if (_latestDraft == null) { RefreshDraftOfferSlotsOffline(); return; }
            int picked = 8 - Mathf.Clamp(_latestDraft.picks_needed, 0, 8);
            if (draftStatusText != null)
            {
                draftStatusText.text = _latestDraft.picks_needed > 0
                    ? $"云游现开三选一 · 第 {picked + 1} / 8 轮 · 战绩 {_latestDraft.wins}胜 {_latestDraft.losses}负 · 随时可暂存离开"
                    : $"云游现开构筑完成（{_latestDraft.wins}胜 {_latestDraft.losses}负）· 点击「开始对战」匹配真人异步镜像！";
            }
            RefreshDraftOfferSlotsFromIds(_latestDraft.current_offers);
        }

        private void RefreshDraftOfferSlotsOffline()
        {
            if (draftStatusText != null)
            {
                draftStatusText.text = $"[离线] 云游现开三选一 · 第 {_offlineDraftRound} / 8 轮 · 7胜3命随时停 · 点击任意一张加入牌组";
            }
            string[] ids = new string[3];
            int baseIdx = (_offlineDraftRound * 3) % Mathf.Max(1, _catalogCards.Length);
            for (int i = 0; i < 3; i++)
            {
                ids[i] = (_catalogCards != null && _catalogCards.Length > 0)
                    ? _catalogCards[(baseIdx + i) % _catalogCards.Length].id
                    : (i == 0 ? "collectible-f01-minion-01" : (i == 1 ? "collectible-f01-spell-01" : "collectible-f01-relic-01"));
            }
            RefreshDraftOfferSlotsFromIds(ids);
        }

        private void RefreshDraftOfferSlotsFromIds(string[] offerIds)
        {
            for (int i = 0; i < 3; i++)
            {
                string cid = (offerIds != null && i < offerIds.Length && !string.IsNullOrEmpty(offerIds[i]))
                    ? offerIds[i]
                    : (i == 0 ? "collectible-f01-minion-01" : (i == 1 ? "collectible-f01-spell-01" : "collectible-f01-relic-01"));
                _draftDisplayedOfferIds[i] = cid;
                CardCatalogEntryDto card = FindCatalogCard(cid);
                string cname = card != null ? card.name : cid;
                string ctype = card != null ? (card.type ?? "minion") : "minion";
                int cost = card != null ? card.cost : 1;
                int atk = card != null ? card.attack : 2;
                int hp = card != null ? card.health : 2;
                bool isSpell = ctype.IndexOf("spell", StringComparison.OrdinalIgnoreCase) >= 0;
                string sub = isSpell ? "法术" : (ctype.IndexOf("relic", StringComparison.OrdinalIgnoreCase) >= 0 ? "法器" : "灵侍");
                if (draftCardFrameImages != null && i < draftCardFrameImages.Length)
                {
                    SetImageSprite(draftCardFrameImages[i], GetCardFrameSprite(cid, ctype));
                }
                if (draftCardArtImages != null && i < draftCardArtImages.Length && artRegistry != null)
                {
                    string artKey = card != null && !string.IsNullOrEmpty(card.art_path)
                        ? card.art_path.Replace(".jpg", "").Replace(".png", "")
                        : "cards/art/" + cid;
                    SetImageSprite(draftCardArtImages[i], artRegistry.GetSprite(artKey));
                }
                if (draftCardButtons != null && i < draftCardButtons.Length && draftCardButtons[i] != null)
                {
                    LingfuUi1to1Kit.BindCardVisual(draftCardButtons[i].transform, cname, cost, atk, hp, sub, !isSpell);
                }
            }
        }

        private CardCatalogEntryDto FindCatalogCard(string cardId)
        {
            if (_catalogCards == null || string.IsNullOrEmpty(cardId)) return null;
            for (int i = 0; i < _catalogCards.Length; i++)
            {
                if (string.Equals(_catalogCards[i].id, cardId, StringComparison.OrdinalIgnoreCase)) return _catalogCards[i];
            }
            return _catalogCards.Length > 0 ? _catalogCards[0] : null;
        }

        public void OnClickDraftPickSlot(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= 3) return;
            string pickedId = _draftDisplayedOfferIds[slotIdx];
            audioManager?.PlaySfx("sfx_button");
            if (_draftModalIsTowerCamp)
            {
                OnClickTowerDeckAction("add_card");
                return;
            }
            if (Profile != null && networkClient != null && _latestDraft != null && _latestDraft.picks_needed > 0)
            {
                networkClient.PostJson<DraftStateResponseDto>("/api/v1/draft/pick", new DraftPickPayload { card_id = pickedId }, resp =>
                {
                    if (resp != null && resp.ok && resp.draft != null)
                    {
                        _latestDraft = resp.draft;
                        fxAnimator?.Play("buff");
                        if (_latestDraft.picks_needed <= 0)
                        {
                            OnClickDraftLaunchButton();
                        }
                        else
                        {
                            RefreshDraftModalFromState();
                        }
                    }
                }, err => SetLog("现开选牌提示：" + err));
                return;
            }
            _offlineDraftRound++;
            if (_offlineDraftRound > 8)
            {
                _offlineDraftRound = 1;
                OnClickDraftLaunchButton();
            }
            else
            {
                RefreshDraftOfferSlotsOffline();
                SetLog($"[离线现开] 已选入「{FindCatalogCard(pickedId)?.name ?? pickedId}」，进入第 {_offlineDraftRound}/8 轮三选一。");
            }
        }

        public void OnClickDraftLaunchButton()
        {
            CloseAllModals();
            if (hallRootPanel != null) hallRootPanel.SetActive(false);
            if (_draftModalIsTowerCamp)
            {
                OnClickTowerLaunchFloor();
                return;
            }
            if (Profile != null && networkClient != null && _latestDraft != null && _latestDraft.picks_needed == 0)
            {
                LaunchDraftGhostBattle();
            }
            else
            {
                StartOfflineSoloSandbox();
            }
        }

        public void OnClickCycleEverlastingPass()
        {
            _passVolumeIndex = (_passVolumeIndex + 1) % EverlastingPassVolumes.Length;
            string volId = EverlastingPassVolumes[_passVolumeIndex];
            audioManager?.PlaySfx("sfx_button");
            if (Profile != null && networkClient != null)
            {
                networkClient.PostJson<ProfileResponseDto>("/api/v1/pass/activate", new PassActivatePayload { volume_id = volId }, resp =>
                {
                    if (resp != null && resp.ok)
                    {
                        Profile.active_pass_volume_id = volId;
                        RefreshFairShopSummary();
                        SetLog($"已切换永不过期游历书架至「{volId}」（4卷任选 · 绝不过期）。");
                    }
                }, err => SetLog("切换游历书架提示：" + err));
            }
            else
            {
                if (fairShopSummaryText != null)
                {
                    fairShopSummaryText.text = $"已切换永不过期游历书架：当前激活「{volId}」（第 {_passVolumeIndex + 1}/4 卷 · 永久不过期）\n" +
                                               "每包内含 5 张卡牌，全靠游玩/邮件/教学免费获取，多余卡牌自动分解灵尘。";
                }
                SetLog($"[离线] 已切换永不过期游历书架至 {volId}（4卷任选不掉队）。");
            }
        }

        public void CloseResultModal()
        {
            if (resultModalPanel != null) resultModalPanel.SetActive(false);
        }

        public void ShowResultModal(bool victory, string detail)
        {
            if (resultModalPanel == null) return;
            _lastChallengeCode = ComputeChallengeCode(_selectedMode, _selectedBoardId, _offlineSandboxActive ? _offlineTurn : (LatestSnapshot != null ? LatestSnapshot.turn_number : 1));
            if (resultTitleText != null) resultTitleText.text = victory ? "对弈获胜" : "惜败一筹";
            if (resultDetailText != null && !string.IsNullOrEmpty(detail))
            {
                resultDetailText.text = $"{detail}\n同局挑衅码：{_lastChallengeCode}（发好友/群聊在「休闲变体」一键复刻本局）";
            }
            if (btnResultCopyChallengeCode != null)
            {
                Text lbl = btnResultCopyChallengeCode.GetComponentInChildren<Text>();
                if (lbl != null) lbl.text = $"复制挑衅码 {_lastChallengeCode}";
            }
            resultModalPanel.SetActive(true);
            inputController?.focusNavigator?.FocusFirstActive();
        }

        public void OnClickCopyChallengeCode()
        {
            if (string.IsNullOrEmpty(_lastChallengeCode))
            {
                _lastChallengeCode = ComputeChallengeCode(_selectedMode, _selectedBoardId, _offlineTurn);
            }
            GUIUtility.systemCopyBuffer = $"我在《灵符对弈》打出了一局精彩对决！在「休闲变体」输入6位同局挑衅码【{_lastChallengeCode}】即可一键复刻本局配置，敢不敢来战？";
            audioManager?.PlaySfx("sfx_button");
            if (btnResultCopyChallengeCode != null)
            {
                Text lbl = btnResultCopyChallengeCode.GetComponentInChildren<Text>();
                if (lbl != null) lbl.text = $"已复制 {_lastChallengeCode}";
            }
            SetLog($"已复制 6 位同局挑衅码 [{_lastChallengeCode}] 到剪贴板，发给好友即可一键复刻本局！");
        }

        public static string ComputeChallengeCode(string mode, string boardId, int turns)
        {
            const string alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
            unchecked
            {
                int h = 17;
                string src = $"{mode}|{boardId}|{turns}";
                for (int i = 0; i < src.Length; i++) h = h * 31 + src[i];
                uint v = (uint)h;
                char[] chars = new char[6];
                chars[0] = 'L';
                chars[1] = 'F';
                for (int i = 2; i < 6; i++)
                {
                    chars[i] = alphabet[(int)(v % (uint)alphabet.Length)];
                    v /= (uint)alphabet.Length;
                }
                return new string(chars);
            }
        }

        public void OnClickStartFreeCosmeticTrial()
        {
            audioManager?.PlaySfx("sfx_button");
            fxAnimator?.Play("reward");
            if (Profile != null && networkClient != null)
            {
                networkClient.PostJson<ProfileResponseDto>("/api/v1/trials/start", new TrialStartPayload { item_id = "finisher_gold_toad" }, resp =>
                {
                    if (fairShopSummaryText != null)
                    {
                        fairShopSummaryText.text = "★ 已开启「招财金蟾终结演出」1 局免费试穿（combat_bonus=0，结算自动回收不强扣）！\n前往对弈触发斩杀即可体验完整全屏演出。";
                    }
                    SetLog("已领取 1 局纯外观免费试穿（0 战斗数值，结算自动回收）。");
                }, _ =>
                {
                    if (fairShopSummaryText != null)
                    {
                        fairShopSummaryText.text = "[试穿预览] 已装备「招财金蟾终结演出」1 局免费体验（0数值纯外观 · 结算自动回收）。";
                    }
                });
            }
            else if (fairShopSummaryText != null)
            {
                fairShopSummaryText.text = "[试穿预览] 已装备「招财金蟾终结演出」1 局免费体验（combat_bonus=0 · 结算自动回收直推收藏）。";
            }
        }

        public void OnClickPreviewGapBundle()
        {
            audioManager?.PlaySfx("sfx_button");
            if (fairShopSummaryText != null)
            {
                fairShopSummaryText.text = "★ Steam 式 8.5 折系列缺口补齐包（combat_bonus == 0）：\n已拥有单品自动全额扣减，仅按剩余未拥有外观 8.5 折报价（带报价防并发错买 · 支持好友赠礼）。";
            }
            SetLog("已打开 Steam 式 8.5 折缺口补齐包报价预览（纯外观 0 数值）。");
        }

        private void AddWuxingComboCharge(int delta)
        {
            _wuxingComboCharge = Mathf.Clamp(_wuxingComboCharge + delta, 0, 3);
            UpdateWuxingComboButtonUi();
        }

        private void UpdateWuxingComboButtonUi()
        {
            if (btnWuxingCombo == null) return;
            Text lbl = btnWuxingCombo.GetComponentInChildren<Text>();
            if (lbl != null)
            {
                lbl.text = _wuxingComboCharge >= 3 ? "★五行合体绝招!" : $"五行合体({_wuxingComboCharge}/3)";
            }
            if (btnWuxingCombo.targetGraphic != null)
            {
                btnWuxingCombo.targetGraphic.color = _wuxingComboCharge >= 3 ? Color.white : new Color(0.84f, 0.88f, 0.86f, 0.92f);
            }
        }

        public void OnClickWuxingComboFinisher()
        {
            if (_wuxingComboCharge < 3 && !(LatestSnapshot != null && LatestSnapshot.wuxing_synergy_turn))
            {
                SetLog($"五行合体充能中（{_wuxingComboCharge}/3）：打出灵符或化劲守势即可与队友/招财金蟾协同充能！");
                return;
            }
            _wuxingComboCharge = 0;
            UpdateWuxingComboButtonUi();
            interactiveTutorial?.NotifyAction("wuxing_combo");
            fxAnimator?.Play("victory");
            audioManager?.PlaySfx("sfx_pack_open");
            gameFeel?.AddTrauma(0.45f);
            gameFeel?.FlashBoss(new Color(1f, 0.88f, 0.38f, 1f), 0.95f);
            heroAnimator?.Play($"{_selectedHeroId}/front3q/cast");
            SetTelegraph("★【五行相生 · 联机/金蟾合体绝招】全屏共鸣爆发！灵符归元轰击 +6 伤！");
            if (_offlineSandboxActive)
            {
                _offlineBossHp = Mathf.Max(0, _offlineBossHp - 6);
                if (bossAnimator != null)
                {
                    if (_offlineBossHp <= 0) bossAnimator.autoReturnClipKey = "";
                    bossAnimator.Play(_offlineBossHp <= 0 ? $"{_selectedBossId}/front3q/defeat" : $"{_selectedBossId}/front3q/hurt");
                }
                UpdateOfflineBattleHudReadouts();
                SetLog($"★ 与默认免费招财金蟾协同触发「五行合体绝招」！对首领造成 6 点爆发伤害（余血 {_offlineBossHp}）！");
                if (_offlineBossHp <= 0)
                {
                    ShowResultModal(true, $"云台道友 · 五行合体绝招斩杀！\n对手：守门小道  ·  回合数：{_offlineTurn} 回合\n0数值公平竞技校验通过");
                }
                return;
            }
            networkClient?.SendBattleAction(new ClientActionDto { type = "hero_power", target_id = "boss" });
            networkClient?.SendBattleAction(new ClientActionDto { type = "trigger_celebration", celebration_id = "celebrate_wuxing_combo" });
        }

        public void OnClickToggleMute()
        {
            if (audioManager == null) return;
            bool muted = audioManager.ToggleMute();
            if (btnToggleMute != null)
            {
                Text lbl = btnToggleMute.GetComponentInChildren<Text>();
                if (lbl != null) lbl.text = muted ? "静音中" : "音效开";
            }
            SetLog(muted ? "已静音（道家音画可随时点击恢复）。" : "已恢复道家五音配乐与招式音效。");
        }

        public void SelectTab(int index)
        {
            ActiveTabIndex = index;
            audioManager?.PlaySfx("sfx_button");
            if (index == 0)
            {
                EnterBattleFromHall();
                return;
            }
            if (tabPanels != null)
            {
                for (int i = 0; i < tabPanels.Length; i++)
                {
                    if (tabPanels[i] != null) tabPanels[i].SetActive(i == index && index != 0);
                }
            }
            if (index == 1) RenderCollectionCard();
            if (index == 2) RefreshTowerAndTutorial();
            if (index == 3) RefreshFairShopSummary();
            if (index == 4) RefreshSocialAndLeaderboards();
            inputController?.focusNavigator?.FocusFirstActive();
        }

        public void ToggleReduceMotion()
        {
            if (gameFeel == null) return;
            gameFeel.reduceMotion = !gameFeel.reduceMotion;
            SetLog(gameFeel.reduceMotion ? "已开启「减弱动态震动」无障碍模式。" : "已恢复默认出牌飞符与受击震屏手感。");
        }

        public void AutoLoginOnline()
        {
            Platform.Login(ticket =>
            {
                if (networkClient == null) return;
                networkClient.PostJson<ProfileResponseDto>("/api/v1/auth/login", new LoginRequestDto
                {
                    account_id = ticket.accountId,
                    nickname = ticket.nickname,
                    channel = ticket.channel
                }, resp =>
                {
                    if (resp != null && resp.ok)
                    {
                        Profile = resp;
                        _latestTower = resp.tower;
                        networkClient.authToken = resp.token;
                        if (hallPlayerNameText != null) hallPlayerNameText.text = string.IsNullOrEmpty(resp.nickname) ? "云台道友" : resp.nickname;
                        if (hallPlayerSubText != null) hallPlayerSubText.text = $"灵玉:{resp.jade} · 卡包:{resp.free_packs} · 0数值";
                        SetHeader($"欢迎 {resp.nickname} | 灵玉:{resp.jade} | 免费卡包:{resp.free_packs} | 未领邮件:{resp.unclaimed_mail_count} | 1-5人随时开战");
                    }
                }, err =>
                {
                    if (hallPlayerNameText != null) hallPlayerNameText.text = "云台道友";
                    if (hallPlayerSubText != null) hallPlayerSubText.text = $"离线试炼 · 0数值 ({Platform.RuntimeBase})";
                    SetHeader($"离线试炼模式就绪（未连接本地平台服：{err}）");
                });
            }, err => SetLog("平台登录提示：" + err));
        }

        // --- Tab 1: 121-Card Collection & 7-Slot Loadout Switcher ---

        private void LoadLocalCardCatalog()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            string path = Path.Combine(Application.streamingAssetsPath, "cards_catalog.json");
            if (File.Exists(path))
            {
                var cat = JsonUtility.FromJson<CardCatalogDto>(File.ReadAllText(path));
                if (cat?.cards != null && cat.cards.Length > 0)
                {
                    _catalogCards = cat.cards;
                    ApplyCollectionFactionFilter(_activeFactionTab);
                }
            }
#else
            StartCoroutine(LoadCatalogWebCoroutine());
#endif
        }

        private IEnumerator LoadCatalogWebCoroutine()
        {
            string url = Path.Combine(Application.streamingAssetsPath, "cards_catalog.json");
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && !string.IsNullOrEmpty(req.downloadHandler.text))
                {
                    var cat = JsonUtility.FromJson<CardCatalogDto>(req.downloadHandler.text);
                    if (cat?.cards != null && cat.cards.Length > 0)
                    {
                        _catalogCards = cat.cards;
                        RenderCollectionCard();
                    }
                }
            }
        }

        private CardCatalogEntryDto[] ActiveCatalogList()
        {
            return (_filteredCards != null && _filteredCards.Length > 0) ? _filteredCards : _catalogCards;
        }

        private void ApplyCollectionFactionFilter(int tabIdx)
        {
            _activeFactionTab = Mathf.Clamp(tabIdx, 0, 4);
            if (_catalogCards == null || _catalogCards.Length == 0)
            {
                _filteredCards = Array.Empty<CardCatalogEntryDto>();
            }
            else if (_activeFactionTab == 0)
            {
                _filteredCards = _catalogCards;
            }
            else
            {
                var list = new List<CardCatalogEntryDto>();
                for (int i = 0; i < _catalogCards.Length; i++)
                {
                    var card = _catalogCards[i];
                    string f = (card.faction ?? "").ToLowerInvariant();
                    string cid = (card.id ?? "").ToLowerInvariant();
                    bool match = _activeFactionTab switch
                    {
                        1 => f.Contains("剑") || f.Contains("f01") || cid.Contains("-f01-"),
                        2 => f.Contains("符") || f.Contains("f02") || cid.Contains("-f02-"),
                        3 => f.Contains("丹") || f.Contains("f03") || cid.Contains("-f03-"),
                        4 => f.Contains("中立") || f.Contains("neutral") || f.Contains("system") || cid.Contains("neutral") || cid.Contains("system"),
                        _ => true
                    };
                    if (match) list.Add(card);
                }
                _filteredCards = list.Count > 0 ? list.ToArray() : _catalogCards;
            }
            _catalogIndex = 0;
            if (collectionFactionTabs != null)
            {
                Sprite spSel = artRegistry != null ? artRegistry.GetSprite("ui/master1to1/collection/slices/tab_selected") : null;
                Sprite spNorm = artRegistry != null ? artRegistry.GetSprite("ui/master1to1/collection/slices/tab_normal") : null;
                for (int i = 0; i < collectionFactionTabs.Length; i++)
                {
                    if (collectionFactionTabs[i] == null) continue;
                    bool isSel = i == _activeFactionTab;
                    var img = collectionFactionTabs[i].GetComponent<Image>();
                    if (img != null && (isSel ? spSel : spNorm) != null) img.sprite = isSel ? spSel : spNorm;
                    var txt = collectionFactionTabs[i].GetComponentInChildren<Text>();
                    if (txt != null && ColorUtility.TryParseHtmlString(isSel ? "#FFF4D0" : "#2D221C", out Color tc)) txt.color = tc;
                }
            }
            RenderCollectionCard();
        }

        private void StepCatalog(int delta)
        {
            var list = ActiveCatalogList();
            if (list == null || list.Length == 0) return;
            _catalogIndex = (_catalogIndex + delta + list.Length) % list.Length;
            RenderCollectionCard();
        }

        private void OnClickSelectCollectionGridSlot(int slotIdx)
        {
            var list = ActiveCatalogList();
            if (list == null || list.Length == 0) return;
            int pageStart = (_catalogIndex / 6) * 6;
            int targetIdx = pageStart + slotIdx;
            if (targetIdx >= 0 && targetIdx < list.Length)
            {
                _catalogIndex = targetIdx;
                RenderCollectionCard();
            }
        }

        private Sprite GetCardFrameSprite(string cardId, string cardType)
        {
            if (artRegistry == null) return null;
            string t = (cardType ?? "").ToLowerInvariant();
            string cid = (cardId ?? "").ToLowerInvariant();
            if (t.Contains("spell") || cid.Contains("-spell-")) return artRegistry.GetSprite("cards/components/frame-spell");
            if (t.Contains("relic") || cid.Contains("-relic-")) return artRegistry.GetSprite("cards/components/frame-relic");
            return artRegistry.GetSprite("cards/components/frame-minion");
        }

        private void RenderCollectionCard()
        {
            if (collectionCardDetailText == null) return;
            var list = ActiveCatalogList();
            if (list == null || list.Length == 0)
            {
                collectionCardDetailText.text = "121 张全卡册就绪（WebGL 端将自动由 StreamingAssets/CDN 拉取）。";
                return;
            }
            if (_catalogIndex >= list.Length) _catalogIndex = 0;
            var c = list[_catalogIndex];
            if (collectionCardTitleText != null) collectionCardTitleText.text = c.name;
            if (collectionFeaturedFrameImage != null) SetImageSprite(collectionFeaturedFrameImage, GetCardFrameSprite(c.id, c.type));
            bool featIsSpell = (c.type ?? "").IndexOf("spell", StringComparison.OrdinalIgnoreCase) >= 0;
            if (collectionFeaturedFrameImage != null && collectionFeaturedFrameImage.transform.parent != null)
            {
                string featSub = featIsSpell ? "法术" : ((c.type ?? "").IndexOf("relic", StringComparison.OrdinalIgnoreCase) >= 0 ? "法器" : "灵侍");
                LingfuUi1to1Kit.BindCardVisual(collectionFeaturedFrameImage.transform.parent, c.name, c.cost, c.attack, c.health, $"{c.faction} · {featSub}", !featIsSpell);
            }
            else if (collectionFeaturedLabelText != null) collectionFeaturedLabelText.text = $"{c.name}\n{c.cost}灵 {c.attack}/{c.health}";
            if (collectionCardOwnedText != null) collectionCardOwnedText.text = $"【{_catalogIndex + 1}/{list.Length}】{c.faction} · {c.rarity} · {c.cost}灵 {c.attack}/{c.health}";
            if (collectionCardImage != null && artRegistry != null && !string.IsNullOrEmpty(c.art_path))
            {
                string key = c.art_path.Replace(".jpg", "").Replace(".png", "");
                SetImageSprite(collectionCardImage, artRegistry.GetSprite(key));
            }
            if (collectionPageText != null)
            {
                int page = (_catalogIndex / 6) + 1;
                int totalPages = Mathf.Max(1, Mathf.CeilToInt(list.Length / 6f));
                collectionPageText.text = $"{page} / {totalPages}";
            }
            if (collectionGridButtons != null && collectionGridButtons.Length > 0)
            {
                int pageStart = (_catalogIndex / 6) * 6;
                for (int i = 0; i < collectionGridButtons.Length; i++)
                {
                    int idx = pageStart + i;
                    bool has = idx < list.Length;
                    if (collectionGridButtons[i] != null) collectionGridButtons[i].gameObject.SetActive(has);
                    if (!has) continue;
                    var gc = list[idx];
                    if (collectionGridFrameImages != null && i < collectionGridFrameImages.Length)
                    {
                        SetImageSprite(collectionGridFrameImages[i], GetCardFrameSprite(gc.id, gc.type));
                    }
                    if (collectionGridCardImages != null && i < collectionGridCardImages.Length && artRegistry != null && !string.IsNullOrEmpty(gc.art_path))
                    {
                        SetImageSprite(collectionGridCardImages[i], artRegistry.GetSprite(gc.art_path.Replace(".jpg", "").Replace(".png", "")));
                    }
                    bool gIsSpell = (gc.type ?? "").IndexOf("spell", StringComparison.OrdinalIgnoreCase) >= 0;
                    string gSub = gIsSpell ? "法术" : ((gc.type ?? "").IndexOf("relic", StringComparison.OrdinalIgnoreCase) >= 0 ? "法器" : "灵侍");
                    if (collectionGridButtons[i] != null)
                    {
                        LingfuUi1to1Kit.BindCardVisual(collectionGridButtons[i].transform, gc.name, gc.cost, gc.attack, gc.health, gSub, !gIsSpell);
                    }
                    else if (collectionGridCardLabels != null && i < collectionGridCardLabels.Length && collectionGridCardLabels[i] != null)
                    {
                        collectionGridCardLabels[i].text = $"{gc.name}\n{gc.cost}灵 {gc.attack}/{gc.health}";
                    }
                }
            }
            string loadoutInfo = Profile != null
                ? $"当前三合一配装：预设{_loadoutSlot}/7 · 道印:{Profile.active_seal_id} · 阵法:{Profile.active_formation_id}"
                : $"离线三合一配装：预设{_loadoutSlot}/7（7套全免费）";
            string animTag = (artRegistry != null && artRegistry.GetFxClip($"{c.id}/front3q/idle") != null)
                ? " · 含5段帧动画"
                : "";
            collectionCardDetailText.text =
                $"{c.lore}\n“{c.voice_line}”\n{loadoutInfo}{animTag}";
        }

        public void OnClickCycleLoadout()
        {
            _loadoutSlot = (_loadoutSlot % 7) + 1;
            string[] seals = { "seal_pierce", "seal_ward", "seal_flow", "seal_mirror" };
            string[] forms = { "form_metal", "form_earth", "form_wood", "form_water", "form_fire" };
            string deckId = _loadoutSlot % 3 == 1 ? "starter-f01" : (_loadoutSlot % 3 == 2 ? "starter-f02" : "starter-f03");
            string sealId = seals[(_loadoutSlot - 1) % seals.Length];
            string formId = forms[(_loadoutSlot - 1) % forms.Length];
            if (Profile != null && networkClient != null)
            {
                networkClient.PostJson<ProfileResponseDto>("/api/v1/loadouts/save", new SaveLoadoutPayload
                {
                    slot = _loadoutSlot, name = $"流派预设 {_loadoutSlot}", deck_id = deckId,
                    seal_id = sealId, formation_id = formId, activate = true
                }, _ =>
                {
                    Profile.active_deck_id = deckId;
                    Profile.active_seal_id = sealId;
                    Profile.active_formation_id = formId;
                    RenderCollectionCard();
                    SetLog($"已激活第 {_loadoutSlot} 套三合一免费配装：{deckId} + {sealId} + {formId}");
                }, err => SetLog("切换配装提示：" + err));
            }
            else
            {
                RenderCollectionCard();
                SetLog($"[离线] 已预览第 {_loadoutSlot}/7 套三合一免费配装：{deckId} + {sealId} + {formId}");
            }
        }

        // --- Tab 2: 10-Floor 《五行幻境》 Tower & 6-Stage Tutorial ---

        public void RefreshTowerAndTutorial()
        {
            if (Profile == null || networkClient == null)
            {
                if (towerStatusText != null)
                {
                    towerStatusText.text = "《五行幻境》十层轻肉鸽周常爬塔（15枚局内五行符印 · 出塔清空0数值溢出）\n" +
                                           $"六关新手引导：当前可一键完成第 {_nextTutorialStage}/6 课领取免费游玩卡包。\n（连接本地平台服后实时同步周最速榜）";
                }
                return;
            }
            networkClient.GetJson<TowerStateResponseDto>("/api/v1/tower/state", resp =>
            {
                if (resp != null && resp.ok && resp.tower != null)
                {
                    _latestTower = resp.tower;
                    string pending = resp.tower.pending_offer_sigil_ids != null && resp.tower.pending_offer_sigil_ids.Length > 0
                        ? string.Join(" / ", resp.tower.pending_offer_sigil_ids) : "无（可直接挑战当前层）";
                    int sigilCount = resp.tower.active_sigil_ids != null ? resp.tower.active_sigil_ids.Length : 0;
                    int runDeckCount = resp.tower.run_deck_card_ids != null ? resp.tower.run_deck_card_ids.Length : 0;
                    int refinedCount = resp.tower.refined_card_ids != null ? resp.tower.refined_card_ids.Length : 0;
                    string campHint = resp.tower.deck_action_available ? "【营地修牌可用：加牌/删废牌/精炼-1费】" : "暂无营地修牌";
                    if (towerStatusText != null)
                    {
                        towerStatusText.text =
                            $"《五行幻境》第 {resp.tower.current_floor}/{resp.max_floors} 层 | 轮次#{resp.tower.run_id} | 累计回合:{resp.tower.run_total_turns}\n" +
                            $"局内肉鸽牌组:{runDeckCount}张（已精炼:{refinedCount} / 已删:{resp.tower.removed_count}）| {campHint}\n" +
                            $"本轮局内五行符印({sigilCount}/9)：{(sigilCount > 0 ? string.Join(",", resp.tower.active_sigil_ids) : "暂无")}\n" +
                            $"待三选一符印：{pending} | 本周最佳层数：{resp.tower.weekly_best_floor}/10\n" +
                            $"六关新手教学位图：{Profile.tutorial_cleared_mask}/63（每关送免费卡包+尘灰）";
                    }
                }
            }, err => SetLog("获取五行幻境状态失败：" + err));
        }

        public void OnClickTowerStart()
        {
            if (Profile == null || networkClient == null) { SetLog("[离线] 已重置 10 层《五行幻境》至第 1 层。"); return; }
            networkClient.PostJson<TowerStateResponseDto>("/api/v1/tower/start", new EmptyPayload(), resp =>
            {
                if (resp != null && resp.ok)
                {
                    _latestTower = resp.tower;
                    RefreshTowerAndTutorial();
                    SetLog("已开启全新一轮《五行幻境》10 层挑战（旧符印已清空，0局外数值溢出）！");
                }
            }, err => SetLog("开启幻境失败：" + err));
        }

        public void OnClickTowerLaunchFloor()
        {
            if (Profile == null || networkClient == null)
            {
                SelectTab(0);
                StartOfflineSoloSandbox();
                return;
            }
            networkClient.PostJson<RoomResponseDto>("/api/v1/tower/launch_floor", new EmptyPayload(), resp =>
            {
                if (resp != null && resp.ok && resp.room != null)
                {
                    CurrentRoom = resp.room;
                    SelectTab(0);
                    ConnectCurrentRoomSocket();
                    SetLog($"已进入《五行幻境》第 {resp.room.tower_floor} 层权威战斗！");
                }
            }, err => SetLog("挑战幻境层提示：" + err));
        }

        public void OnClickTowerPickSigil()
        {
            if (Profile == null || networkClient == null || _latestTower?.pending_offer_sigil_ids == null || _latestTower.pending_offer_sigil_ids.Length == 0)
            {
                SetLog("当前暂无待三选一的幻境符印（通关当前层后解锁三选一）。");
                return;
            }
            string pickId = _latestTower.pending_offer_sigil_ids[0];
            networkClient.PostJson<TowerStateResponseDto>("/api/v1/tower/pick_sigil", new PickSigilPayload { sigil_id = pickId }, resp =>
            {
                if (resp != null && resp.ok)
                {
                    _latestTower = resp.tower;
                    fxAnimator?.Play("buff");
                    RefreshTowerAndTutorial();
                    SetLog($"已选取局内符印「{pickId}」，晋级第 {resp.tower.current_floor} 层！");
                }
            }, err => SetLog("选取符印失败：" + err));
        }

        public void OnClickTowerDeckAction(string action)
        {
            if (Profile == null || networkClient == null || _latestTower == null || !_latestTower.deck_action_available)
            {
                SetLog("当前暂无可用营地修牌操作（通关幻境层后解锁一次免费加牌/删废牌/精炼）。");
                return;
            }
            string cardId = "";
            if (action == "add_card" && _latestTower.pending_card_offers != null && _latestTower.pending_card_offers.Length > 0)
            {
                cardId = _latestTower.pending_card_offers[0];
            }
            else if ((action == "remove_card" || action == "refine_card") && _latestTower.run_deck_card_ids != null && _latestTower.run_deck_card_ids.Length > 0)
            {
                cardId = _latestTower.run_deck_card_ids[0];
            }
            networkClient.PostJson<TowerStateResponseDto>("/api/v1/tower/deck_action", new TowerDeckActionPayload
            {
                action = action,
                card_id = cardId
            }, resp =>
            {
                if (resp != null && resp.ok)
                {
                    _latestTower = resp.tower;
                    fxAnimator?.Play("buff");
                    RefreshTowerAndTutorial();
                    SetLog($"幻境营地修牌完成（{action}：{cardId}），零数值溢出，出塔自动清空！");
                }
            }, err => SetLog("幻境修牌失败：" + err));
        }

        public void OnClickCompleteNextTutorial()
        {
            int stage = _nextTutorialStage;
            _nextTutorialStage = (_nextTutorialStage % 6) + 1;
            if (Profile == null || networkClient == null)
            {
                fxAnimator?.Play("reward");
                SetLog($"[离线] 已体验新手引导第 {stage}/6 课（免费游玩卡包+1、尘灰+50）。");
                return;
            }
            networkClient.PostJson<TutorialCompleteResponseDto>("/api/v1/tutorial/complete", new TutorialStagePayload { stage = stage }, resp =>
            {
                if (resp != null && resp.ok)
                {
                    Profile.tutorial_cleared_mask = resp.cleared_mask;
                    Profile.free_packs = resp.free_packs;
                    Profile.dust = resp.dust;
                    fxAnimator?.Play("reward");
                    RefreshTowerAndTutorial();
                    SetLog($"完成教学第 {resp.stage}/6 课！获得免费卡包 +{resp.packs_added}、尘灰 +{resp.dust_added}。");
                }
            }, err => SetLog("教学登记提示：" + err));
        }

        // --- Tab 3: 良心阁 (0-P2W) & Free Card Pack Opener ---

        private void RefreshFairShopSummary()
        {
            if (packVisualImage != null && artRegistry != null)
            {
                SetImageSprite(packVisualImage, artRegistry.GetSprite("packs/pack-01--sealed"));
                packVisualImage.color = new Color(1f, 1f, 1f, 0.01f);
            }
            if (fairShopJadeText != null) fairShopJadeText.text = Profile != null ? $"灵玉 {Profile.jade}" : "灵玉 680";
            if (fairShopPacksText != null) fairShopPacksText.text = Profile != null ? $"免费卡包 {Profile.free_packs}" : "免费卡包 3";
            if (fairShopDustText != null) fairShopDustText.text = Profile != null ? $"灵尘 {Profile.dust}" : "灵尘 1200";
            if (fairShopSummaryText == null) return;
            if (Profile == null)
            {
                fairShopSummaryText.text = "良心阁（全商城 combat_bonus == 0 · 严禁付费抽卡）\n" +
                                           "• 4 卷永不过期游历书架 · 0 打卡轻享月卡 · 8.5 折系列补齐 · 永久免广告卡\n" +
                                           "• 免费游玩卡包（仅靠对局/邮件/教学获得，绝不售卖）：点击「开启免费卡包」体验 5 连翻牌与 FX 演出！";
                return;
            }
            fairShopSummaryText.text =
                $"外观灵玉：{Profile.jade} | 尘灰：{Profile.dust} | 4周灵玉蓄水池：{Profile.reservoir_balance}/1600\n" +
                $"免费游玩卡包：{Profile.free_packs} 包（仅游玩赠送，绝不卖卡包/抽卡）\n" +
                $"永不过期游历书架（4卷）当前激活：{Profile.active_pass_volume_id} | 永久免广告：{(Profile.ad_free_forever ? "已开通" : "未开通")}";
        }

        public void OnClickOpenFreePack()
        {
            if (packVisualImage != null && artRegistry != null)
            {
                SetImageSprite(packVisualImage, artRegistry.GetSprite("packs/pack-01--open_shell"));
                packVisualImage.color = Color.white;
            }
            fxAnimator?.Play("pack_open");
            audioManager?.PlaySfx("sfx_pack_open");

            if (Profile == null || networkClient == null)
            {
                if (fairShopSummaryText != null)
                {
                    fairShopSummaryText.text = "[离线开包演出] 拆开 1 包免费游玩卡包（paid_gacha=false, combat_bonus=0）：\n" +
                                               "1. 听风剑童(普通)  2. 清风一剑(普通)  3. 借风换位(稀有)  4. 青炉丹童(普通)  5. 太虚星符(传说)！";
                }
                SetLog("播放 pack_open 逐帧特效！已展示 5 张免费游玩卡包开包结果。");
                return;
            }
            networkClient.PostJson<PackOpenResponseDto>("/api/v1/packs/open", new PackOpenPayload { pack_style = "pack-01" }, resp =>
            {
                if (resp != null && resp.ok && resp.revealed_cards != null)
                {
                    Profile.free_packs = resp.free_packs_left;
                    Profile.dust = resp.dust;
                    if (fairShopPacksText != null) fairShopPacksText.text = $"免费卡包 {Profile.free_packs}";
                    if (fairShopDustText != null) fairShopDustText.text = $"灵尘 {Profile.dust}";
                    var names = new List<string>();
                    foreach (var c in resp.revealed_cards)
                    {
                        names.Add($"{c.name}[{c.rarity}]{(c.is_surplus ? "+尘" + c.dust_converted : "")}");
                    }
                    if (fairShopSummaryText != null)
                    {
                        fairShopSummaryText.text = $"★ 免费游玩卡包开启成功（0氪无抽卡）！剩余 {resp.free_packs_left} 包 · 溢出自动分解尘灰 +{resp.surplus_dust}\n" +
                                                   string.Join("  |  ", names);
                    }
                    SetLog("开启免费卡包成功：" + string.Join("、", names));
                }
            }, err => SetLog("开包提示（可先到社交页一键领取新手邮件获取免费卡包）：" + err));
        }

        public void OnClickClaimReservoir()
        {
            if (Profile == null || networkClient == null)
            {
                fxAnimator?.Play("reward");
                SetLog("[离线] 领取 4 周滚动灵玉蓄水池（不上线也不掉队，最高累计 1600 灵玉）。");
                return;
            }
            networkClient.PostJson<ProfileResponseDto>("/api/v1/reservoir/claim", new EmptyPayload(), resp =>
            {
                if (resp != null && resp.ok)
                {
                    Profile.jade = resp.jade;
                    Profile.reservoir_balance = resp.reservoir_balance;
                    fxAnimator?.Play("reward");
                    RefreshFairShopSummary();
                    SetLog("已领取 4 周灵玉蓄水池，当前外观灵玉：" + Profile.jade);
                }
            }, err => SetLog("领取蓄水池提示：" + err));
        }

        public void OnClickCycleFxPreview()
        {
            string key = FxPreviewCycle[_fxPreviewIndex % FxPreviewCycle.Length];
            _fxPreviewIndex++;
            bool played = fxAnimator != null && fxAnimator.Play(key);
            SetLog($"已触发真实帧动画 FX「{key}」（播放状态：{played}，共 {artRegistry?.FxClipCount ?? 0} 套已验收 FX 图集）。");
        }

        // --- Tab 4: Friends, Welcome Mail 1-Click Claim & Elo / Tower Leaderboards ---

        public void OnClickClaimAllMail()
        {
            if (Profile == null || networkClient == null)
            {
                fxAnimator?.Play("reward");
                SetLog("[离线] 已一键领取全部系统邮件（免费卡包+3、尘灰+150、灵玉+100）。");
                return;
            }
            networkClient.PostJson<MailClaimResponseDto>("/api/v1/mail/claim", new MailClaimPayload { mail_id = "all" }, resp =>
            {
                if (resp != null && resp.ok)
                {
                    Profile.free_packs = resp.free_packs;
                    Profile.dust = resp.dust;
                    Profile.jade = resp.jade;
                    Profile.unclaimed_mail_count = 0;
                    fxAnimator?.Play("reward");
                    RefreshSocialAndLeaderboards();
                    SetLog($"一键领邮成功（{resp.claimed_count}封）：免费卡包+{resp.packs_added}、尘灰+{resp.dust_added}、灵玉+{resp.jade_added}！");
                }
            }, err => SetLog("领取邮件失败：" + err));
        }

        public void RefreshSocialAndLeaderboards()
        {
            if (socialSummaryText == null && (socialRankRowTexts == null || socialRankRowTexts.Length == 0)) return;
            if (Profile == null || networkClient == null)
            {
                if (socialStandingText != null) socialStandingText.text = "离线试炼 · 论道积分 1200 · 未读邮件 3 封";
                if (socialMailCardTexts != null && socialMailCardTexts.Length >= 3)
                {
                    if (socialMailCardTexts[0] != null) socialMailCardTexts[0].text = "云台来信 · 未读 (3)";
                    if (socialMailCardTexts[1] != null) socialMailCardTexts[1].text = "修习奖励 · 可领取";
                    if (socialMailCardTexts[2] != null) socialMailCardTexts[2].text = "好友切磋 · 随时开战";
                }
                else if (socialMailSummaryText != null)
                {
                    socialMailSummaryText.text = "云台来信 · 未读 (3)";
                }
                string[] demoRows =
                {
                    "云边听风      元婴      1640 分",
                    "松月闲人      元婴      1600 分",
                    "小葫芦        金丹      1560 分",
                    "青竹客        金丹      1520 分",
                    "丹砂一粒      金丹      1480 分",
                    "灯下观云      金丹      1440 分"
                };
                if (socialRankRowTexts != null && socialRankRowTexts.Length > 0)
                {
                    for (int i = 0; i < socialRankRowTexts.Length && i < demoRows.Length; i++)
                    {
                        if (socialRankRowTexts[i] != null) socialRankRowTexts[i].text = demoRows[i];
                    }
                }
                else if (socialSummaryText != null)
                {
                    socialSummaryText.text = string.Join("\n", demoRows);
                }
                return;
            }
            if (socialStandingText != null) socialStandingText.text = $"道友 {Profile.nickname} · 论道 Elo {Profile.rating} · 未读邮件 {Profile.unclaimed_mail_count} 封";
            if (socialMailCardTexts != null && socialMailCardTexts.Length >= 3)
            {
                if (socialMailCardTexts[0] != null) socialMailCardTexts[0].text = Profile.unclaimed_mail_count > 0 ? $"云台来信 · 未读 ({Profile.unclaimed_mail_count})" : "云台来信 · 已全领";
                if (socialMailCardTexts[1] != null) socialMailCardTexts[1].text = Profile.unclaimed_mail_count > 0 ? "修习奖励 · 一键领取" : "修习奖励 · 已领取";
                if (socialMailCardTexts[2] != null) socialMailCardTexts[2].text = "好友切磋 · 随时开战";
            }
            else if (socialMailSummaryText != null)
            {
                socialMailSummaryText.text = Profile.unclaimed_mail_count > 0
                    ? $"云台来信 · 未读 ({Profile.unclaimed_mail_count})"
                    : "云台来信 · 已全部领取";
            }
            networkClient.GetJson<RankLeaderboardResponseDto>("/api/v1/rank/leaderboard", rankResp =>
            {
                if (socialRankRowTexts != null && socialRankRowTexts.Length > 0)
                {
                    for (int i = 0; i < socialRankRowTexts.Length; i++)
                    {
                        if (socialRankRowTexts[i] == null) continue;
                        if (rankResp?.entries != null && i < rankResp.entries.Length)
                        {
                            var e = rankResp.entries[i];
                            socialRankRowTexts[i].text = $"{e.nickname}      Elo {e.rating}      {e.matches_won}胜/{e.matches_played}局";
                        }
                        else
                        {
                            socialRankRowTexts[i].text = "";
                        }
                    }
                }
                else if (socialSummaryText != null)
                {
                    var lines = new List<string> { $"道友 {Profile.nickname} | 当前论道 Elo：{Profile.rating} | 未领邮件：{Profile.unclaimed_mail_count}" };
                    lines.Add("— 论道 Elo 榜 Top 5 —");
                    if (rankResp?.entries != null)
                    {
                        for (int i = 0; i < rankResp.entries.Length && i < 5; i++)
                        {
                            var e = rankResp.entries[i];
                            lines.Add($"#{e.rank} {e.nickname} · Elo {e.rating}（{e.matches_won}胜/{e.matches_played}局）");
                        }
                    }
                    socialSummaryText.text = string.Join("\n", lines);
                }
            }, err => SetLog("刷新榜单提示：" + err));
        }

        // --- Tab 0: Battle Board Controls ---

        public void OnClickCycleMode()
        {
            _modeIndex = (_modeIndex + 1) % ModesCycle.Length;
            _selectedMode = ModesCycle[_modeIndex];
            string cn = _selectedMode switch
            {
                "escort_rescue" => "公平轮换·护卫救援(1-5人防误杀)",
                "stance_shift" => "公平轮换·灵侍法术易势(免费预设)",
                "duel_pvp" => "1v1 实时对弈(单人配AI)",
                "draft_ghost" => "云游试剑·现开三选一+异步真人镜像(随时停/7胜3命)",
                "async_ghost" => "异步镜像天梯(零等待/不掉线/随时停)",
                "landlord_1v2" => "1v2 掌教斗地主(45血掌教vs2小道士)",
                "duo_2v2" => "2v2 双人组排对抗(队友互奶免误伤)",
                "blitz_sync" => "3分钟同步极速·立誓倍筹(6回合20血)",
                "puzzle_lab" => "残局破阵解谜(无限重试+6位码自出题)",
                _ => "1-5人弹性秘境共斗"
            };
            SetTelegraph($"当前模式：{cn}");
            SetLog($"已切换模式：{cn}");
        }

        public void OnClickCycleBoard()
        {
            int idx = 1;
            if (_selectedBoardId.StartsWith("board-") && int.TryParse(_selectedBoardId.Substring(6), out int cur))
            {
                idx = (cur % 6) + 1;
            }
            _selectedBoardId = $"board-{idx:D2}";
            ApplyBoardVisuals(_selectedBoardId);
            ApplyHeroAndBossPortraits(_selectedHeroId, $"enemy-{idx:D2}");
            SetLog($"已切换棋盘：{_selectedBoardId}");
        }

        public void OnClickCreateAndStartElasticBattle()
        {
            _resultModalShownForMatch = false;
            CloseResultModal();
            if (Profile == null || networkClient == null)
            {
                StartOfflineSoloSandbox();
                return;
            }
            _offlineSandboxActive = false;
            if (_selectedMode == "draft_ghost" || _selectedMode == "async_ghost")
            {
                OnClickDraftQuickLaunch(_selectedMode);
                return;
            }
            if (_selectedMode == "puzzle_lab")
            {
                string pid = $"puzzle_{(_nextPuzzleIndex % 6) + 1:D2}";
                _nextPuzzleIndex = (_nextPuzzleIndex + 1) % 6;
                OnClickLaunchPuzzle(pid);
                return;
            }
            networkClient.PostJson<RoomResponseDto>("/api/v1/rooms/create", new RoomCreateRequestDto
            {
                mode = _selectedMode,
                board_id = _selectedBoardId,
                hero_id = _selectedHeroId,
                deck_id = Profile.active_deck_id,
                enable_prep = false,
                ban_slots = 0
            }, created =>
            {
                if (created == null || !created.ok || created.room == null)
                {
                    StartOfflineSoloSandbox();
                    return;
                }
                CurrentRoom = created.room;
                SetLog($"已创建 1-5 人弹性房 [{CurrentRoom.room_code}]（{_selectedMode}），立即开战...");
                networkClient.PostJson<RoomResponseDto>("/api/v1/rooms/start", new StartRoomPayload
                {
                    room_code = CurrentRoom.room_code
                }, started =>
                {
                    if (started == null || !started.ok || started.room == null)
                    {
                        StartOfflineSoloSandbox();
                        return;
                    }
                    CurrentRoom = started.room;
                    ConnectCurrentRoomSocket();
                }, _ => StartOfflineSoloSandbox());
            }, _ => StartOfflineSoloSandbox());
        }

        private void ConnectCurrentRoomSocket()
        {
            if (CurrentRoom == null || Profile == null || CurrentRoom.members == null) return;
            string bTok = "";
            foreach (var m in CurrentRoom.members)
            {
                if (m.player_id == Profile.player_id) { bTok = m.battle_token; break; }
            }
            if (string.IsNullOrEmpty(bTok)) return;
            string url = $"{CurrentRoom.battle_ws_url}?room_id={CurrentRoom.room_id}&player_id={Uri.EscapeDataString(Profile.player_id)}&token={bTok}";
            networkClient.ConnectWebSocket(url);
        }

        public void OnClickReconnect()
        {
            if (CurrentRoom == null || Profile == null || networkClient == null) return;
            networkClient.PostJson<ReconnectResponseDto>("/api/v1/rooms/reconnect", new ReconnectPayload
            {
                room_id = CurrentRoom.room_id
            }, resp =>
            {
                if (resp != null && resp.ok)
                {
                    string url = $"{resp.battle_ws_url}?room_id={resp.room_id}&player_id={Uri.EscapeDataString(resp.player_id)}&token={resp.battle_token}";
                    networkClient.ConnectWebSocket(url);
                    SetLog("已通过平台票据发起一键断线重连。");
                }
            }, err => SetLog("重连失败：" + err));
        }

        public void OnClickPlayHandSlot(int slotIdx)
        {
            if (_offlineSandboxActive)
            {
                OnClickPlayFirstCard();
                return;
            }
            if (LatestSnapshot == null || Profile == null || networkClient == null) return;
            if (LatestSnapshot.phase == "prep")
            {
                networkClient.SendBattleAction(new ClientActionDto { type = "lock_prep" });
                return;
            }
            if (LatestSnapshot.phase == "mulligan")
            {
                networkClient.SendBattleAction(new ClientActionDto { type = "mulligan", replace_indices = Array.Empty<int>() });
                return;
            }
            PlayerBattleDto me = FindMe(LatestSnapshot);
            if (me?.hand == null || slotIdx < 0 || slotIdx >= me.hand.Length) return;
            var card = me.hand[slotIdx];
            if (card.cost > me.mana)
            {
                SetLog($"灵气不足：「{card.name}」需 {card.cost} 点灵气，当前 {me.mana} 点。");
                return;
            }
            networkClient.SendBattleAction(new ClientActionDto
            {
                type = "play_card",
                hand_instance_id = card.instance_id,
                target_id = "boss"
            });
            AddWuxingComboCharge(1);
            interactiveTutorial?.NotifyAction("play_card");
            if (gameFeel != null && handCardArtImages != null && slotIdx < handCardArtImages.Length && handCardArtImages[slotIdx] != null)
            {
                Vector3 dst = bossPortraitImage != null ? bossPortraitImage.transform.position : (fxAnimator != null ? fxAnimator.transform.position : handCardArtImages[slotIdx].transform.position + Vector3.up * 200f);
                gameFeel.PlayCardFly(handCardArtImages[slotIdx].sprite, handCardArtImages[slotIdx].transform.position, dst);
            }
            if (!string.IsNullOrEmpty(card.voice_line))
            {
                SetLog($"打出「{card.name}」{card.voice_line}");
            }
        }

        public void OnClickPlayFirstCard()
        {
            if (_offlineSandboxActive)
            {
                if (_offlineMana > 0)
                {
                    _offlineMana--;
                    int dmg = _offlineBossExposed ? 4 : 3;
                    _offlineBossHp = Mathf.Max(0, _offlineBossHp - dmg);
                    string fx = _offlineBossHp <= 0 ? "victory" : "spell_sword";
                    fxAnimator?.Play(fx);
                    audioManager?.PlayForFxKey(fx);
                    heroAnimator?.Play(_offlineBossHp <= 0 ? $"{_selectedHeroId}/front3q/victory" : $"{_selectedHeroId}/front3q/attack");
                    if (bossAnimator != null)
                    {
                        if (_offlineBossHp <= 0) bossAnimator.autoReturnClipKey = "";
                        bossAnimator.Play(_offlineBossHp <= 0 ? $"{_selectedBossId}/front3q/defeat" : $"{_selectedBossId}/front3q/hurt");
                    }
                    RefreshOfflineHandSlots();
                    UpdateOfflineBattleHudReadouts();
                    AddWuxingComboCharge(1);
                    interactiveTutorial?.NotifyAction("play_card");
                    SetLog($"[离线试炼] 施放清风一剑造成 {dmg} 伤！“风起竹动，请道友赐教！” 首领余血：{_offlineBossHp}");
                    if (_offlineBossHp <= 0)
                    {
                        SetLog("[离线试炼] 试炼首领伏诛！触发金蟾镇印终结演出！");
                        ShowResultModal(true, $"云台道友 · 离线单人试炼\n对手：守门小道  ·  回合数：{_offlineTurn} 回合\n0数值公平竞技校验通过");
                    }
                }
                else
                {
                    SetLog("[离线试炼] 本回合灵气已用尽，请按 Space 结束回合。");
                }
                return;
            }
            if (LatestSnapshot == null || Profile == null || networkClient == null) return;
            if (LatestSnapshot.phase == "prep")
            {
                networkClient.SendBattleAction(new ClientActionDto { type = "lock_prep" });
                return;
            }
            if (LatestSnapshot.phase == "mulligan")
            {
                networkClient.SendBattleAction(new ClientActionDto { type = "mulligan", replace_indices = Array.Empty<int>() });
                return;
            }
            PlayerBattleDto me = FindMe(LatestSnapshot);
            if (me?.hand == null) return;
            for (int i = 0; i < me.hand.Length; i++)
            {
                if (me.hand[i].cost <= me.mana)
                {
                    OnClickPlayHandSlot(i);
                    return;
                }
            }
            SetLog("当前无足够灵气可打出的手牌，可化劲守势、发动英雄技能或结束回合。");
        }

        public void OnClickVowDouble()
        {
            if (networkClient == null || !networkClient.IsConnected)
            {
                _offlineVowMultiplier = Mathf.Min(8, _offlineVowMultiplier * 2);
                fxAnimator?.Play("buff");
                audioManager?.PlaySfx("sfx_spell");
                SetTelegraph($"【立誓倍筹】本局筹码已翻倍至 x{_offlineVowMultiplier}（3分钟同步极速心理博弈 · 0数值）");
                SetLog($"[离线试炼] 发动立誓倍筹！当前筹码倍率 x{_offlineVowMultiplier}。");
                return;
            }
            networkClient.SendBattleAction(new ClientActionDto { type = "vow_double" });
        }

        public void OnClickDraftQuickLaunch(string mode)
        {
            if (Profile == null || networkClient == null) { StartOfflineSoloSandbox(); return; }
            networkClient.GetJson<DraftStateResponseDto>("/api/v1/draft/state", st =>
            {
                if (st != null && st.ok && st.draft != null && st.draft.active && st.draft.mode == mode && st.draft.picks_needed == 0)
                {
                    _latestDraft = st.draft;
                    LaunchDraftGhostBattle();
                    return;
                }
                networkClient.PostJson<DraftStateResponseDto>("/api/v1/draft/start", new DraftStartPayload
                {
                    mode = mode,
                    faction = "f01",
                    hero_id = _selectedHeroId
                }, started =>
                {
                    if (started == null || !started.ok || started.draft == null) { StartOfflineSoloSandbox(); return; }
                    _latestDraft = started.draft;
                    if (_latestDraft.picks_needed > 0)
                    {
                        AutoCompleteDraftPicksAndLaunch();
                    }
                    else
                    {
                        LaunchDraftGhostBattle();
                    }
                }, _ => StartOfflineSoloSandbox());
            }, _ => StartOfflineSoloSandbox());
        }

        private void AutoCompleteDraftPicksAndLaunch()
        {
            if (_latestDraft == null || _latestDraft.picks_needed <= 0)
            {
                LaunchDraftGhostBattle();
                return;
            }
            string cardId = _latestDraft.current_offers != null && _latestDraft.current_offers.Length > 0
                ? _latestDraft.current_offers[0] : "";
            networkClient.PostJson<DraftStateResponseDto>("/api/v1/draft/pick", new DraftPickPayload { card_id = cardId }, resp =>
            {
                if (resp != null && resp.ok && resp.draft != null)
                {
                    _latestDraft = resp.draft;
                    SetLog($"云游试剑三选一构筑中：剩余 {_latestDraft.picks_needed} 轮...");
                    AutoCompleteDraftPicksAndLaunch();
                }
            }, err => SetLog("现开选牌失败：" + err));
        }

        private void LaunchDraftGhostBattle()
        {
            networkClient.PostJson<DraftLaunchResponseDto>("/api/v1/draft/launch_battle", new DraftLaunchPayload
            {
                board_id = _selectedBoardId
            }, resp =>
            {
                if (resp == null || !resp.ok || resp.room == null) { StartOfflineSoloSandbox(); return; }
                CurrentRoom = resp.room;
                string gName = resp.ghost_opponent != null ? resp.ghost_opponent.nickname : "云游镜像";
                SetLog($"云游试剑匹配真实玩家快照「{gName}」（随时停/零等待），开战！");
                ConnectCurrentRoomSocket();
            }, _ => StartOfflineSoloSandbox());
        }

        public void OnClickLaunchPuzzle(string puzzleIdOrCode)
        {
            if (Profile == null || networkClient == null) { StartOfflineSoloSandbox(); return; }
            var payload = new PuzzleLaunchPayload();
            if (!string.IsNullOrEmpty(puzzleIdOrCode) && puzzleIdOrCode.Length == 6 && !puzzleIdOrCode.StartsWith("puzzle_"))
            {
                payload.share_code = puzzleIdOrCode;
            }
            else
            {
                payload.puzzle_id = string.IsNullOrEmpty(puzzleIdOrCode) ? "puzzle_01" : puzzleIdOrCode;
            }
            networkClient.PostJson<PuzzleLaunchResponseDto>("/api/v1/puzzles/launch", payload, resp =>
            {
                if (resp == null || !resp.ok || resp.room == null) { StartOfflineSoloSandbox(); return; }
                CurrentRoom = resp.room;
                string title = resp.puzzle != null ? resp.puzzle.title : payload.puzzle_id;
                SetLog($"已进入残局破阵「{title}」（无时限 · 零体力 · 无限重试）！");
                ConnectCurrentRoomSocket();
            }, _ => StartOfflineSoloSandbox());
        }

        public void OnClickDefendGuard()
        {
            if (_offlineSandboxActive)
            {
                if (_offlineMana >= 1)
                {
                    _offlineMana--;
                    _offlineGuardActive = true;
                    fxAnimator?.Play("shield");
                    audioManager?.PlaySfx("sfx_shield");
                    RefreshOfflineHandSlots();
                    UpdateOfflineBattleHudReadouts();
                    AddWuxingComboCharge(1);
                    interactiveTutorial?.NotifyAction("defend_guard");
                    SetLog("[离线试炼] 运起化劲守势（+4护甲），下回合成功化解重劈将触发首领破绽(+25%易伤)！");
                }
                return;
            }
            AddWuxingComboCharge(1);
            interactiveTutorial?.NotifyAction("defend_guard");
            networkClient?.SendBattleAction(new ClientActionDto { type = "defend_guard" });
        }

        public void OnClickHeroPower()
        {
            if (_offlineSandboxActive)
            {
                if (_offlineMana >= 2)
                {
                    _offlineMana -= 2;
                    _offlineBossHp = Mathf.Max(0, _offlineBossHp - 2);
                    fxAnimator?.Play("hero_power");
                    audioManager?.PlaySfx("sfx_spell");
                    heroAnimator?.Play($"{_selectedHeroId}/front3q/cast");
                    if (bossAnimator != null)
                    {
                        if (_offlineBossHp <= 0) bossAnimator.autoReturnClipKey = "";
                        bossAnimator.Play(_offlineBossHp <= 0 ? $"{_selectedBossId}/front3q/defeat" : $"{_selectedBossId}/front3q/hurt");
                    }
                    RefreshOfflineHandSlots();
                    UpdateOfflineBattleHudReadouts();
                    interactiveTutorial?.NotifyAction("hero_power");
                    SetLog($"[离线试炼] 发动剑气斩！首领余血：{_offlineBossHp}");
                    if (_offlineBossHp <= 0)
                    {
                        ShowResultModal(true, $"云台道友 · 离线单人试炼\n对手：守门小道  ·  回合数：{_offlineTurn} 回合\n0数值公平竞技校验通过");
                    }
                }
                return;
            }
            interactiveTutorial?.NotifyAction("hero_power");
            networkClient?.SendBattleAction(new ClientActionDto { type = "hero_power", target_id = "boss" });
        }

        public void OnClickEndTurn()
        {
            if (_offlineSandboxActive)
            {
                _offlineTurn++;
                _offlineMana = Mathf.Min(10, _offlineTurn + 1);
                _offlineBossExposed = _offlineGuardActive;
                _offlineGuardActive = false;
                fxAnimator?.Play("turn");
                bossAnimator?.Play($"{_selectedBossId}/front3q/attack");
                string expText;
                if (_offlineBossExposed)
                {
                    expText = "化劲成功！首领露出破绽(+25%易伤)，下回合改以蓄力回春反制！";
                }
                else if (_offlineBossHp <= 14 && _offlineTurn % 2 == 0)
                {
                    expText = "首领气血偏低，下回合蓄力回春(+4血+群攻)，可用破盾/断脉压制！";
                }
                else
                {
                    expText = "首领审时度势，下回合重劈点名，可提前化劲守势触发破绽！";
                }
                SetTelegraph($"[离线第{_offlineTurn}回合] {expText}");
                SetLog($"[离线试炼] 进入第 {_offlineTurn} 回合，灵气 {_offlineMana}。{expText}");
                RefreshOfflineHandSlots();
                UpdateOfflineBattleHudReadouts();
                interactiveTutorial?.NotifyAction("end_turn");
                return;
            }
            interactiveTutorial?.NotifyAction("end_turn");
            networkClient?.SendBattleAction(new ClientActionDto { type = "end_turn" });
        }

        public void OnClickTablePet()
        {
            fxAnimator?.Play("reward");
            SetLog("招财三足金蟾吐出一串亮晶晶的铜钱，摇尾喝彩！（纯外观桌宠，0战斗数值）");
        }

        public void OnClickRedPacketRain()
        {
            fxAnimator?.Play("reward");
            if (_offlineSandboxActive)
            {
                SetLog("[离线试炼] 触发全桌招财红包雨！金元宝纷飞同乐（0战斗数值）");
                return;
            }
            networkClient?.SendBattleAction(new ClientActionDto
            {
                type = "trigger_celebration",
                celebration_id = "celebrate_red_packet_rain"
            });
        }

        public void StartOfflineSoloSandbox()
        {
            _offlineSandboxActive = true;
            _resultModalShownForMatch = false;
            CloseResultModal();
            _offlineTurn = 1;
            _offlineMana = 2;
            _offlineBossHp = 26;
            _offlineGuardActive = false;
            _offlineBossExposed = false;
            _wuxingComboCharge = 1;
            UpdateWuxingComboButtonUi();
            fxAnimator?.Play("turn");
            audioManager?.PlayBgm("bgm_battle");
            if (heroAnimator != null)
            {
                heroAnimator.autoReturnClipKey = $"{_selectedHeroId}/front3q/idle";
                heroAnimator.Play($"{_selectedHeroId}/front3q/enter");
            }
            if (bossAnimator != null)
            {
                bossAnimator.autoReturnClipKey = $"{_selectedBossId}/front3q/idle";
                bossAnimator.Play($"{_selectedBossId}/front3q/enter");
            }
            UpdateOfflineBattleHudReadouts();
            SetTelegraph("首领预告：下回合重劈点名！点击「化劲守势」接招可触发破绽(+25%易伤)");
            SetLog("已启动单人离线沙盒：支持点击手牌、化劲守势、英雄技能（H）、结束回合（Space）与全桌红包雨（F）。");
            RefreshOfflineHandSlots();
        }

        private void UpdateOfflineBattleHudReadouts()
        {
            int maxMana = Mathf.Min(10, _offlineTurn + 1);
            SetHeader($"第 {_offlineTurn} 回合");
            if (battleBossNameText != null) battleBossNameText.text = "守门小道";
            if (battleBossHpText != null) battleBossHpText.text = $"生命 {_offlineBossHp} · 护盾 0";
            if (battleHeroHpText != null) battleHeroHpText.text = _offlineGuardActive ? "生命 30 · 甲 4" : "生命 30";
            if (battleOppHandText != null) battleOppHandText.text = "对手手牌 3";
            if (battleOppDeckText != null) battleOppDeckText.text = "牌库 18";
            if (battleOppManaText != null) battleOppManaText.text = $"灵气 {maxMana}/{maxMana}";
            if (battleRelicStatText != null) battleRelicStatText.text = "攻击 1 · 耐久 2";
            if (handSummaryText != null) handSummaryText.text = $"灵气 {_offlineMana}/{maxMana}  ·  手牌 4/10  ·  牌库 18  ·  0数值公平竞技";
        }

        private void HandleWsConnected()
        {
            audioManager?.PlayBgm("bgm_battle");
            SetLog("战斗服 WebSocket 已连通，等待权威牌局状态快照...");
        }

        private void HandleWsMessage(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            var snap = JsonUtility.FromJson<BattleSnapshotDto>(raw);
            if (snap == null || snap.type != "state_snapshot") return;
            LatestSnapshot = snap;
            ApplyBoardVisuals(snap.board_id);
            if (snap.boss != null) ApplyHeroAndBossPortraits(_selectedHeroId, snap.boss.boss_id);

            // Trigger human-paced AI/Boss step playback coroutine when structured steps arrive;
            // otherwise play single matching FX clip directly.
            if (snap.ai_turn_steps != null && snap.ai_turn_steps.Length > 0)
            {
                string sig = $"{snap.turn_number}:{snap.ai_turn_steps.Length}:{snap.ai_turn_steps[snap.ai_turn_steps.Length - 1].summary}";
                if (sig != _lastPlayedAiStepsSig)
                {
                    _lastPlayedAiStepsSig = sig;
                    _lastPlayedSnapshotEvent = snap.last_event;
                    if (_aiPacingCoroutine != null) StopCoroutine(_aiPacingCoroutine);
                    _aiPacingCoroutine = StartCoroutine(PlayAITurnStepsCoroutine(snap.ai_turn_steps, snap.last_event));
                }
            }
            else
            {
                if (_aiPacingCoroutine != null)
                {
                    StopCoroutine(_aiPacingCoroutine);
                    _aiPacingCoroutine = null;
                }
                if (!string.IsNullOrEmpty(snap.last_fx_key) && snap.last_event != _lastPlayedSnapshotEvent)
                {
                    _lastPlayedSnapshotEvent = snap.last_event;
                    fxAnimator?.Play(snap.last_fx_key);
                    audioManager?.PlayForFxKey(snap.last_fx_key);
                    TriggerHeroCombatFeedback(snap.last_fx_key, snap.phase, snap.winner_team);
                }
            }

            string themeTag = string.IsNullOrEmpty(snap.shared_board_theme) ? "默认道韵" : "全队共享·春节招财";
            string floorTag = snap.tower_floor > 0 ? $" · 幻境第{snap.tower_floor}层" : "";
            string turnTag = snap.max_turns > 0 ? $"回合{snap.turn_number}/{snap.max_turns}" : $"回合{snap.turn_number}";
            string vowTag = snap.mode == "blitz_sync" ? $" · 筹码x{Math.Max(1, snap.vow_multiplier)}" : "";
            string bossPart = snap.boss != null ? $" | 首领:{snap.boss.name} {snap.boss.hp}/{snap.boss.max_hp}(盾{snap.boss.shield})" : "";
            SetHeader(snap.max_turns > 0 ? $"第 {snap.turn_number}/{snap.max_turns} 回合" : $"第 {snap.turn_number} 回合");
            if (snap.boss != null)
            {
                if (battleBossNameText != null) battleBossNameText.text = snap.boss.name;
                if (battleBossHpText != null) battleBossHpText.text = $"生命 {snap.boss.hp}/{snap.boss.max_hp} · 护盾 {snap.boss.shield}";
            }
            if (battleOppHandText != null) battleOppHandText.text = $"{snap.player_count}人 · {themeTag}";
            if (battleOppDeckText != null) battleOppDeckText.text = string.IsNullOrEmpty(floorTag) ? $"模式:{snap.mode}" : floorTag.Trim();
            if (battleOppManaText != null) battleOppManaText.text = string.IsNullOrEmpty(vowTag) ? $"阶段:{snap.phase}" : vowTag.Trim();

            var bannerParts = new List<string>();
            if (snap.wuxing_synergy_turn)
            {
                _wuxingComboCharge = 3;
                UpdateWuxingComboButtonUi();
                bannerParts.Add("【五行相生合击回合 · 合体绝招就绪!】");
            }
            if (!string.IsNullOrEmpty(snap.current_stance)) bannerParts.Add("当前易势:" + snap.current_stance);
            if (!string.IsNullOrEmpty(snap.ghost_opponent_name)) bannerParts.Add($"异步镜像对手:{snap.ghost_opponent_name}");
            if (!string.IsNullOrEmpty(snap.puzzle_title)) bannerParts.Add($"残局「{snap.puzzle_title}」提示:{snap.puzzle_hint}");
            if (snap.boss != null)
            {
                if (snap.boss.exposed)
                {
                    int pct = snap.boss.exposed_bonus_pct > 0 ? snap.boss.exposed_bonus_pct : 25;
                    bannerParts.Add($"【首领破绽 +{pct}%易伤】");
                }
                if (snap.boss.escort_alive) bannerParts.Add($"回春护卫HP:{snap.boss.escort_hp}/{snap.boss.escort_max_hp}(勿误杀)");
                if (!string.IsNullOrEmpty(snap.boss.intent)) bannerParts.Add(snap.boss.intent);
            }
            if (!string.IsNullOrEmpty(snap.triggered_finisher_id)) bannerParts.Add("★ 终结演出:" + snap.triggered_finisher_id);
            if (!string.IsNullOrEmpty(snap.last_celebration_banner)) bannerParts.Add("🧧 " + snap.last_celebration_banner);
            SetTelegraph(bannerParts.Count > 0 ? string.Join(" | ", bannerParts) : "自由对弈中（零体力 · 随时停）");

            if (_aiPacingCoroutine == null)
            {
                SetLog(snap.last_event);
            }
            PlayerBattleDto me = FindMe(snap);
            if (me != null)
            {
                if (battleHeroHpText != null) battleHeroHpText.text = me.armor > 0 ? $"生命 {me.hp} · 甲 {me.armor}" : $"生命 {me.hp}/{me.max_hp}";
                if (battleRelicStatText != null) battleRelicStatText.text = $"道印:{me.seal_id}";
                if (handSummaryText != null)
                {
                    string teamTag = string.IsNullOrEmpty(me.team) ? "" : $" | {me.team}队{(string.IsNullOrEmpty(me.role) ? "" : "·" + me.role)}";
                    int handCnt = me.hand != null ? me.hand.Length : 0;
                    handSummaryText.text = $"灵气 {me.mana}/{me.max_mana}  ·  手牌 {handCnt}/10  ·  牌库 {me.deck_count}{teamTag}  ·  0数值公平";
                }
                RefreshOnlineHandSlots(me.hand, me.mana);
            }
            if (snap.phase == "finished" && !_resultModalShownForMatch)
            {
                _resultModalShownForMatch = true;
                bool won = snap.winner_team == "players" || (Profile != null && snap.winner_team == Profile.player_id);
                string oppName = snap.boss != null ? snap.boss.name : (string.IsNullOrEmpty(snap.ghost_opponent_name) ? "论道对手" : snap.ghost_opponent_name);
                ShowResultModal(won, $"{(Profile != null ? Profile.nickname : "云台道友")} · {snap.mode}{floorTag}\n对手：{oppName}  ·  回合数：{snap.turn_number} 回合\n0数值公平竞技校验通过{bossPart}");
            }
        }

        private void TriggerHeroCombatFeedback(string fxKey, string phase, string winnerTeam)
        {
            string hid = string.IsNullOrEmpty(_selectedHeroId) ? "hero-01" : _selectedHeroId;
            string bid = string.IsNullOrEmpty(_selectedBossId) ? "enemy-01" : _selectedBossId;
            if (phase == "finished")
            {
                bool won = winnerTeam == "players" || (Profile != null && winnerTeam == Profile.player_id);
                if (heroAnimator != null)
                {
                    heroAnimator.autoReturnClipKey = "";
                    heroAnimator.Play($"{hid}/front3q/{(won ? "victory" : "defeat")}");
                }
                if (bossAnimator != null)
                {
                    bossAnimator.autoReturnClipKey = "";
                    bossAnimator.Play($"{bid}/front3q/{(won ? "defeat" : "attack")}");
                }
                gameFeel?.AddTrauma(won ? 0.25f : 0.40f);
                return;
            }
            if (heroAnimator != null) heroAnimator.autoReturnClipKey = $"{hid}/front3q/idle";
            if (bossAnimator != null) bossAnimator.autoReturnClipKey = $"{bid}/front3q/idle";
            switch (fxKey)
            {
                case "attack":
                    heroAnimator?.Play($"{hid}/front3q/attack");
                    bossAnimator?.Play($"{bid}/front3q/hurt");
                    gameFeel?.AddTrauma(0.28f);
                    gameFeel?.FlashBoss(new Color(1f, 0.88f, 0.55f, 1f), 0.75f);
                    break;
                case "spell_sword":
                case "spell_talisman":
                case "spell_alchemy":
                case "hero_power":
                    heroAnimator?.Play($"{hid}/front3q/cast");
                    bossAnimator?.Play($"{bid}/front3q/hurt");
                    gameFeel?.AddTrauma(0.18f);
                    gameFeel?.FlashBoss(new Color(1f, 0.85f, 0.45f, 1f), 0.65f);
                    break;
                case "debuff":
                    heroAnimator?.Play($"{hid}/front3q/hurt");
                    bossAnimator?.Play($"{bid}/front3q/attack");
                    gameFeel?.AddTrauma(0.25f);
                    gameFeel?.FlashHero(new Color(0.95f, 0.35f, 0.30f, 1f), 0.75f);
                    break;
                case "heal":
                case "shield":
                    gameFeel?.FlashHero(new Color(0.55f, 0.96f, 0.68f, 1f), 0.55f);
                    break;
            }
        }

        private IEnumerator PlayAITurnStepsCoroutine(AITurnStepDto[] steps, string finalEvent)
        {
            for (int i = 0; i < steps.Length; i++)
            {
                var st = steps[i];
                if (st == null) continue;
                if (!string.IsNullOrEmpty(st.summary)) SetLog(st.summary);
                if (!string.IsNullOrEmpty(st.fx_key))
                {
                    fxAnimator?.Play(st.fx_key);
                    audioManager?.PlayForFxKey(st.fx_key);
                    TriggerHeroCombatFeedback(st.fx_key, LatestSnapshot != null ? LatestSnapshot.phase : "battle", LatestSnapshot != null ? LatestSnapshot.winner_team : "");
                }
                float sec = Mathf.Clamp(st.delay_ms, 250, 900) / 1000f;
                yield return new WaitForSecondsRealtime(sec);
            }
            if (!string.IsNullOrEmpty(finalEvent)) SetLog(finalEvent);
            _aiPacingCoroutine = null;
        }

        private void RefreshOnlineHandSlots(CardInstanceDto[] hand, int manaAvailable)
        {
            if (handCardButtons == null) return;
            int count = hand != null ? Mathf.Min(hand.Length, handCardButtons.Length) : 0;
            LayoutFannedHand(count, i =>
            {
                var card = hand[i];
                Sprite sp = null;
                if (artRegistry != null && !string.IsNullOrEmpty(card.art_path))
                {
                    sp = artRegistry.GetSprite(card.art_path.Replace(".jpg", "").Replace(".png", ""));
                }
                bool isSpell = (card.type ?? "").IndexOf("spell", StringComparison.OrdinalIgnoreCase) >= 0;
                string sub = isSpell ? "法术" : ((card.type ?? "").IndexOf("relic", StringComparison.OrdinalIgnoreCase) >= 0 ? "法器" : "灵侍");
                return (sp, card.name, card.cost, card.attack, card.health, sub, !isSpell, card.type ?? "", card.cost <= manaAvailable);
            });
        }

        private void RefreshOfflineHandSlots()
        {
            if (handCardButtons == null || artRegistry == null) return;
            string[] sampleIds = { "collectible-f01-minion-01", "collectible-f01-minion-02", "collectible-f01-spell-01", "collectible-f01-minion-03", "system-compensation-01" };
            string[] sampleNames = { "听风剑童", "青竹剑客", "清风一剑", "松纹剑侍", "借气符" };
            string[] sampleSubs = { "灵侍", "灵侍 · 疾风", "法术 · 伤3", "灵侍 · 护阵", "法术 · +1灵" };
            string[] sampleTypes = { "minion", "minion", "spell", "minion", "spell" };
            int[] sampleCosts = { 1, 1, 1, 2, 0 };
            int[] sampleAtks = { 2, 2, 0, 2, 0 };
            int[] sampleHps = { 2, 2, 0, 3, 0 };
            int count = Mathf.Min(sampleIds.Length, handCardButtons.Length);
            LayoutFannedHand(count, i => (
                artRegistry.GetSprite("cards/art/" + sampleIds[i]),
                sampleNames[i],
                sampleCosts[i],
                sampleAtks[i],
                sampleHps[i],
                sampleSubs[i],
                sampleTypes[i] != "spell",
                sampleTypes[i],
                sampleCosts[i] <= _offlineMana
            ));
        }

        private void LayoutFannedHand(int activeCount, Func<int, (Sprite art, string name, int cost, int atk, int hp, string subtitle, bool showAtkHp, string cardType, bool affordable)> getCardInfo)
        {
            int slots = handCardButtons.Length;
            bool useTrayPixels = handCardTray != null;
            float trayW = useTrayPixels ? handCardTray.rect.width : 1068f;
            if (trayW <= 10f) trayW = 1068f;
            float cardW = activeCount <= 5 ? 156f : Mathf.Clamp((trayW - 24f) / Mathf.Max(1, activeCount) * 1.15f, 114f, 156f);
            float cardH = Mathf.Round(cardW / 0.75f);
            float stepX = activeCount <= 1 ? 0f : Mathf.Min(cardW + 38f, (trayW - cardW - 16f) / (activeCount - 1));
            float startX = -(stepX * (activeCount - 1)) * 0.5f;

            for (int i = 0; i < slots; i++)
            {
                Button btn = handCardButtons[i];
                if (btn == null) continue;
                bool active = i < activeCount;
                btn.gameObject.SetActive(active);
                if (!active) continue;

                var info = getCardInfo(i);
                btn.interactable = true;
                float t = activeCount <= 1 ? 0f : (i / (float)(activeCount - 1)) * 2f - 1f;
                var rt = btn.transform as RectTransform;
                if (rt != null)
                {
                    if (useTrayPixels)
                    {
                        rt.anchorMin = new Vector2(0.5f, 0.5f);
                        rt.anchorMax = new Vector2(0.5f, 0.5f);
                        rt.pivot = new Vector2(0.5f, 0.5f);
                        rt.sizeDelta = new Vector2(Mathf.Round(cardW), Mathf.Round(cardH));
                        float yArch = (1f - t * t) * 5f;
                        rt.anchoredPosition = new Vector2(Mathf.Round(startX + i * stepX), Mathf.Round(yArch));
                        rt.localRotation = Quaternion.Euler(0f, 0f, -t * Mathf.Min(4.5f, activeCount * 0.55f));
                    }
                    else
                    {
                        float spanWidth = Mathf.Min(0.46f, Mathf.Max(0.14f, activeCount * 0.088f));
                        float halfW = 0.056f;
                        float xCenter = 0.505f + t * (spanWidth * 0.5f);
                        float yLift = (1f - t * t) * 0.022f;
                        rt.anchorMin = new Vector2(xCenter - halfW, 0.148f + yLift);
                        rt.anchorMax = new Vector2(xCenter + halfW, 0.338f + yLift);
                        rt.localRotation = Quaternion.Euler(0f, 0f, -t * Mathf.Min(8f, activeCount * 1.1f));
                    }
                }
                if (btn.targetGraphic != null)
                {
                    btn.targetGraphic.color = info.affordable ? Color.white : new Color(0.76f, 0.72f, 0.68f, 0.90f);
                }
                if (handCardFrameImages != null && i < handCardFrameImages.Length && handCardFrameImages[i] != null)
                {
                    SetImageSprite(handCardFrameImages[i], GetCardFrameSprite("", info.cardType));
                }
                LingfuUi1to1Kit.BindCardVisual(btn.transform, info.name, info.cost, info.atk, info.hp, info.subtitle, info.showAtkHp);
                if (handCardArtImages != null && i < handCardArtImages.Length && handCardArtImages[i] != null)
                {
                    handCardArtImages[i].sprite = info.art;
                    handCardArtImages[i].enabled = info.art != null;
                }
            }
        }

        private PlayerBattleDto FindMe(BattleSnapshotDto snap)
        {
            if (snap?.players == null || Profile == null) return null;
            foreach (var p in snap.players)
            {
                if (p.player_id == Profile.player_id) return p;
            }
            return null;
        }

        private bool _isDownloadingTheme;

        public void OnClickCycleTheme()
        {
            if (ThemeResolver == null || _isDownloadingTheme) return;
            audioManager?.PlaySfx("sfx_button");
            string next = ThemeResolver.GetNextThemeId();
            if (string.IsNullOrEmpty(next) || string.Equals(next, ThemeResolver.ActiveThemeId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            RequestSwitchTheme(next);
        }

        public void RequestSwitchTheme(string targetThemeId)
        {
            if (ThemeResolver == null || string.IsNullOrEmpty(targetThemeId) || _isDownloadingTheme) return;
            if (ThemeResolver.IsThemeLocallyReady(targetThemeId))
            {
                ThemeResolver.SetTheme(targetThemeId);
                SetLog($"已实时切换客户端视觉风格：{LingfuThemeResolver.GetDisplayName(targetThemeId)}（玩法/数值/联机协议 100% 互通）。");
                return;
            }
            if (remoteLoader == null || ThemeResolver is not LingfuThemeResolver concreteResolver)
            {
                SetLog($"风格「{LingfuThemeResolver.GetDisplayName(targetThemeId)}」未内置在首包中，且未挂载远端资源拉取器。");
                return;
            }
            _isDownloadingTheme = true;
            SetThemeSwitchButtonLabel("拉取中...");
            bool includePortrait = orientationController == null || orientationController.IsPortraitActive ||
                                   string.Equals(concreteResolver.DeliveryConfig?.build_orientation, "both", StringComparison.OrdinalIgnoreCase) ||
                                   string.Equals(concreteResolver.DeliveryConfig?.build_orientation, "portrait", StringComparison.OrdinalIgnoreCase);
            SetLog($"正在按配置从远端资源源拉取「{LingfuThemeResolver.GetDisplayName(targetThemeId)}」资源包...");
            remoteLoader.EnsureThemeDownloaded(
                targetThemeId,
                includePortrait,
                concreteResolver,
                (progress, status) => SetThemeSwitchButtonLabel($"拉取 {Mathf.RoundToInt(progress * 100f)}%"),
                (ok, msg) =>
                {
                    _isDownloadingTheme = false;
                    if (ok && concreteResolver.SetTheme(targetThemeId))
                    {
                        SetLog($"已拉取并切换至「{LingfuThemeResolver.GetDisplayName(targetThemeId)}」（{msg}，玩法/数值/联机 100% 互通）。");
                    }
                    else
                    {
                        ApplyActiveThemeVisuals(concreteResolver.ActiveThemeId);
                        SetLog($"切换「{LingfuThemeResolver.GetDisplayName(targetThemeId)}」未完成：{msg}，已保持当前风格。");
                    }
                });
        }

        private void SetThemeSwitchButtonLabel(string text)
        {
            if (btnHallThemeSwitch != null)
            {
                Text lbl = btnHallThemeSwitch.GetComponentInChildren<Text>();
                if (lbl != null) lbl.text = text;
            }
            if (btnPortraitThemeSwitch != null)
            {
                Text lbl = btnPortraitThemeSwitch.GetComponentInChildren<Text>();
                if (lbl != null) lbl.text = text;
            }
        }

        public void ApplyActiveThemeVisuals(string themeId)
        {
            if (ThemeResolver == null) return;
            if (hallShellImage != null)
            {
                Sprite sp = ThemeResolver.ResolveMasterShell("hall");
                if (sp != null) hallShellImage.sprite = sp;
            }
            if (battleHudShellImage != null)
            {
                Sprite sp = ThemeResolver.ResolveMasterShell("battle_hud");
                if (sp != null) battleHudShellImage.sprite = sp;
            }
            if (modesShellImage != null)
            {
                Sprite sp = ThemeResolver.ResolveMasterShell("modes", portrait: false);
                if (sp != null) modesShellImage.sprite = sp;
            }
            if (portraitHallShellImage != null)
            {
                Sprite sp = ThemeResolver.ResolveMasterShell("hall", portrait: true);
                if (sp != null) portraitHallShellImage.sprite = sp;
            }
            if (portraitBattleHudShellImage != null)
            {
                Sprite sp = ThemeResolver.ResolveMasterShell("battle_hud", portrait: true);
                if (sp != null) portraitBattleHudShellImage.sprite = sp;
            }
            if (portraitModesShellImage != null)
            {
                Sprite sp = ThemeResolver.ResolveMasterShell("modes", portrait: true);
                if (sp != null) portraitModesShellImage.sprite = sp;
            }
            if (themeSliceBindings != null)
            {
                for (int i = 0; i < themeSliceBindings.Length; i++)
                {
                    var b = themeSliceBindings[i];
                    if (b.image == null || string.IsNullOrEmpty(b.screenId) || string.IsNullOrEmpty(b.sliceId)) continue;
                    Sprite sp = ThemeResolver.ResolveMasterSlice(b.screenId, b.sliceId, b.portrait);
                    if (sp != null)
                    {
                        b.image.sprite = sp;
                        b.image.type = sp.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                    }
                }
            }
            if (themeNodeBindings != null)
            {
                var layoutByScreen = new Dictionary<string, MasterLayoutDto>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < themeNodeBindings.Length; i++)
                {
                    var nb = themeNodeBindings[i];
                    if (nb.target == null || string.IsNullOrEmpty(nb.screenId) || string.IsNullOrEmpty(nb.nodeId)) continue;
                    string cacheKey = (nb.portrait ? "P:" : "L:") + nb.screenId;
                    if (!layoutByScreen.TryGetValue(cacheKey, out var dto))
                    {
                        dto = ThemeResolver.ResolveMasterLayout(nb.screenId, nb.portrait);
                        layoutByScreen[cacheKey] = dto;
                    }
                    MasterNodeRecordDto nd = dto?.FindNode(nb.nodeId);
                    if (nd == null) continue;
                    LingfuUi1to1Kit.PlaceWithExplicitAnchor(nb.target, dto, nd);
                    if (nb.labelText != null && !string.IsNullOrEmpty(nd.colorHex) && ColorUtility.TryParseHtmlString(nd.colorHex, out Color tc))
                    {
                        nb.labelText.color = tc;
                    }
                }
            }
            string shortThemeName = themeId == LingfuThemeResolver.ThemeCocCartoon ? "欧美卡通" : (themeId == LingfuThemeResolver.ThemeNative ? "青瓷星澜" : "道家Q版");
            if (btnHallThemeSwitch != null)
            {
                Text lbl = btnHallThemeSwitch.GetComponentInChildren<Text>();
                if (lbl != null) lbl.text = $"画风:{shortThemeName}";
            }
            if (btnPortraitThemeSwitch != null)
            {
                Text lbl = btnPortraitThemeSwitch.GetComponentInChildren<Text>();
                if (lbl != null) lbl.text = $"画风:{shortThemeName}";
            }
            ApplyBoardVisuals(_selectedBoardId);
        }

        public void ApplyBoardVisuals(string boardId)
        {
            if (artRegistry == null || string.IsNullOrEmpty(boardId)) return;
            bool nonDefaultTheme = ThemeResolver != null && !string.Equals(ThemeResolver.ActiveThemeId, LingfuThemeResolver.ThemeDaoQ, StringComparison.OrdinalIgnoreCase);
            if (nonDefaultTheme)
            {
                Sprite themedBoard = ThemeResolver.ResolveBoardPreview(boardId);
                if (themedBoard != null)
                {
                    SetImageSprite(boardBackground, themedBoard);
                    if (boardTable != null) boardTable.enabled = false;
                    if (boardForeground != null) boardForeground.enabled = false;
                    if (boardProps != null) boardProps.enabled = false;
                    return;
                }
            }
            SetImageSprite(boardBackground, artRegistry.GetSprite($"boards/{boardId}/background"));
            SetImageSprite(boardTable, artRegistry.GetSprite($"boards/{boardId}/table"));
            SetImageSprite(boardForeground, artRegistry.GetSprite($"boards/{boardId}/foreground"));
            SetImageSprite(boardProps, artRegistry.GetSprite($"boards/{boardId}/props"));
        }

        public void ApplyHeroAndBossPortraits(string heroId, string bossId)
        {
            if (artRegistry == null) return;
            if (!string.IsNullOrEmpty(heroId)) _selectedHeroId = heroId;
            bool bossChanged = !string.IsNullOrEmpty(bossId) && !string.Equals(_selectedBossId, bossId, StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(bossId)) _selectedBossId = bossId;
            SetImageSprite(heroPortraitImage, artRegistry.GetSprite($"characters/{_selectedHeroId}/avatar-512"));
            SetImageSprite(bossPortraitImage, artRegistry.GetSprite($"characters/{_selectedBossId}/avatar-512"));
            if (heroAnimator != null)
            {
                heroAnimator.autoReturnClipKey = $"{_selectedHeroId}/front3q/idle";
            }
            if (bossAnimator != null)
            {
                string idleKey = $"{_selectedBossId}/front3q/idle";
                bossAnimator.autoReturnClipKey = idleKey;
                if (bossChanged || !bossAnimator.IsPlaying)
                {
                    bossAnimator.Play(idleKey);
                }
            }
        }

        private static void SetImageSprite(Image img, Sprite sp)
        {
            if (img == null) return;
            if (sp != null)
            {
                img.sprite = sp;
                img.enabled = true;
            }
        }
        private void SetHeader(string text) { if (headerStatusText != null) headerStatusText.text = text; }
        private void SetTelegraph(string text) { if (telegraphBannerText != null) telegraphBannerText.text = text; }
        private void SetLog(string text) { if (battleLogText != null) battleLogText.text = text; }

        [Serializable] private class EmptyPayload { }
        [Serializable] private class StartRoomPayload { public string room_code; }
        [Serializable] private class ReconnectPayload { public string room_id; }
        [Serializable] private class PickSigilPayload { public string sigil_id; }
        [Serializable] private class TutorialStagePayload { public int stage; }
        [Serializable] private class PackOpenPayload { public string pack_style; }
        [Serializable] private class MailClaimPayload { public string mail_id; }
        [Serializable] private class TowerDeckActionPayload { public string action; public string card_id; }
        [Serializable] private class DraftStartPayload { public string mode; public string faction; public string hero_id; }
        [Serializable] private class DraftPickPayload { public string card_id; }
        [Serializable] private class DraftLaunchPayload { public string board_id; }
        [Serializable] private class PuzzleLaunchPayload { public string puzzle_id; public string share_code; }
        [Serializable] private class PassActivatePayload { public string volume_id; }
        [Serializable] private class TrialStartPayload { public string item_id; }
        [Serializable]
        private class SaveLoadoutPayload
        {
            public int slot;
            public string name;
            public string deck_id;
            public string seal_id;
            public string formation_id;
            public bool activate;
        }
    }
}
