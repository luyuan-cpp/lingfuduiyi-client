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

        [Header("5-Tab Navigation")]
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

        [Header("Battle Interactive Buttons")]
        public Button btnStartElastic;
        public Button btnPlayCard;
        public Button btnDefendGuard;
        public Button btnHeroPower;
        public Button btnEndTurn;
        public Button btnCycleMode;
        public Button btnSwitchBoard;
        public Button btnTablePet;
        public Button btnRedPacketRain;

        [Header("Playable Hand Card Slots (up to 10 fanned cards)")]
        public Button[] handCardButtons;
        public Image[] handCardArtImages;
        public Text[] handCardLabels;

        [Header("Tab 1: 121-Card Collection & 7-Loadout Switcher")]
        public Image collectionCardImage;
        public Text collectionCardDetailText;
        public Button btnCardPrev;
        public Button btnCardNext;
        public Button btnLoadoutCycle;

        [Header("Tab 2: 10-Floor 《五行幻境》 Tower & 6-Stage Tutorial")]
        public Text towerStatusText;
        public Button btnTowerStart;
        public Button btnTowerLaunch;
        public Button btnTowerPickFirstSigil;
        public Button btnTutorialNext;

        [Header("Tab 3: 良心阁 (0-P2W) & 免费游玩卡包开启")]
        public Image packVisualImage;
        public Text fairShopSummaryText;
        public Button btnOpenFreePack;
        public Button btnClaimReservoir;
        public Button btnPlayFxPreview;

        [Header("Tab 4: 好友、系统邮件与论道/幻境双榜")]
        public Text socialSummaryText;
        public Button btnClaimAllMail;
        public Button btnRefreshSocialAndRanks;

        public IPlatformService Platform { get; private set; }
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
        private bool _offlineGuardActive;
        private bool _offlineBossExposed;

        private CardCatalogEntryDto[] _catalogCards = Array.Empty<CardCatalogEntryDto>();
        private int _catalogIndex;
        private int _loadoutSlot = 1;
        private int _nextTutorialStage = 1;
        private TowerProgressDto _latestTower;
        private string _lastPlayedSnapshotEvent = "";
        private string _lastPlayedAiStepsSig = "";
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
                fairPlayBadgeText.text = $"良心红线已锁：0数值 · 0抽卡 · 0体力 · 1-5人随时开战 | 底座:{Platform.RuntimeBase}({Platform.ChannelId})";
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

            // Tab buttons
            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    int tabIdx = i;
                    if (tabButtons[i] != null) tabButtons[i].onClick.AddListener(() => SelectTab(tabIdx));
                }
            }

            // Battle buttons
            if (btnStartElastic != null) btnStartElastic.onClick.AddListener(OnClickCreateAndStartElasticBattle);
            if (btnPlayCard != null) btnPlayCard.onClick.AddListener(OnClickPlayFirstCard);
            if (btnDefendGuard != null) btnDefendGuard.onClick.AddListener(OnClickDefendGuard);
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
            if (btnOpenFreePack != null) btnOpenFreePack.onClick.AddListener(OnClickOpenFreePack);
            if (btnClaimReservoir != null) btnClaimReservoir.onClick.AddListener(OnClickClaimReservoir);
            if (btnPlayFxPreview != null) btnPlayFxPreview.onClick.AddListener(OnClickCycleFxPreview);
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

            LoadLocalCardCatalog();
            ApplyBoardVisuals(_selectedBoardId);
            ApplyHeroAndBossPortraits(_selectedHeroId, _selectedBossId);
            heroAnimator?.Play($"{_selectedHeroId}/front3q/idle");
            bossAnimator?.Play($"{_selectedBossId}/front3q/idle");
            audioManager?.PlayBgm("bgm_lobby");
            RefreshOfflineHandSlots();
            SelectTab(0);
            AutoLoginOnline();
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
            Sprite tabSel = artRegistry != null ? artRegistry.GetSprite("ui/controls/tab_horizontal--selected") : null;
            Sprite tabNorm = artRegistry != null ? artRegistry.GetSprite("ui/controls/tab_horizontal--normal") : null;
            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    if (tabButtons[i] != null && tabButtons[i].image != null)
                    {
                        Sprite sp = (i == index) ? tabSel : tabNorm;
                        if (sp != null) tabButtons[i].image.sprite = sp;
                    }
                }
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
                        SetHeader($"欢迎 {resp.nickname} | 灵玉:{resp.jade} | 免费卡包:{resp.free_packs} | 未领邮件:{resp.unclaimed_mail_count} | 1-5人随时开战");
                    }
                }, err =>
                {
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
                    RenderCollectionCard();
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

        private void StepCatalog(int delta)
        {
            if (_catalogCards == null || _catalogCards.Length == 0) return;
            _catalogIndex = (_catalogIndex + delta + _catalogCards.Length) % _catalogCards.Length;
            RenderCollectionCard();
        }

        private void RenderCollectionCard()
        {
            if (collectionCardDetailText == null) return;
            if (_catalogCards == null || _catalogCards.Length == 0)
            {
                collectionCardDetailText.text = "121 张全卡册就绪（WebGL 端将自动由 StreamingAssets/CDN 拉取）。";
                return;
            }
            var c = _catalogCards[_catalogIndex];
            if (collectionCardImage != null && artRegistry != null && !string.IsNullOrEmpty(c.art_path))
            {
                string key = c.art_path.Replace(".jpg", "").Replace(".png", "");
                SetImageSprite(collectionCardImage, artRegistry.GetSprite(key));
            }
            string loadoutInfo = Profile != null
                ? $"当前三合一配装：预设{_loadoutSlot}/7 · 道印:{Profile.active_seal_id} · 阵法:{Profile.active_formation_id}"
                : $"离线三合一配装：预设{_loadoutSlot}/7（7套全免费）";
            string animTag = (artRegistry != null && artRegistry.GetFxClip($"{c.id}/front3q/idle") != null)
                ? " · 已绑全套5段帧动画"
                : "";
            collectionCardDetailText.text =
                $"【{_catalogIndex + 1}/{_catalogCards.Length}】{c.name}（{c.faction} · {c.rarity} · {c.cost}灵 {c.attack}/{c.health}{animTag}）\n" +
                $"典故：{c.lore}\n台词：{c.voice_line}\n{loadoutInfo}";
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
            }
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
            if (socialSummaryText == null) return;
            if (Profile == null || networkClient == null)
            {
                socialSummaryText.text = "社交、邮件与论道/幻境双榜（纯技术切磋 · 0战力榜逼氪）\n" +
                                         "• 好友与私聊、切磋邀战、系统邮件一键领奖均已就绪\n" +
                                         "• 论道 Elo 榜仅统计 PvP 竞技局，娱乐轮换与爬塔零掉分压力。";
                return;
            }
            networkClient.GetJson<RankLeaderboardResponseDto>("/api/v1/rank/leaderboard", rankResp =>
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
                    SetLog($"[离线试炼] 施放清风一剑造成 {dmg} 伤！“风起竹动，请道友赐教！” 首领余血：{_offlineBossHp}");
                    if (_offlineBossHp <= 0) SetLog("[离线试炼] 试炼首领伏诛！触发金蟾镇印终结演出！");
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
                SetLog("立誓倍筹仅在 3 分钟同步极速对弈（blitz_sync）联机中可用。");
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
                    SetLog("[离线试炼] 运起化劲守势（+4护甲），下回合成功化解重劈将触发首领破绽(+25%易伤)！");
                }
                return;
            }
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
                    SetLog($"[离线试炼] 发动剑气斩！首领余血：{_offlineBossHp}");
                }
                return;
            }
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
                return;
            }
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
            _offlineTurn = 1;
            _offlineMana = 2;
            _offlineBossHp = 26;
            _offlineGuardActive = false;
            _offlineBossExposed = false;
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
            SetHeader("离线单人秒开沙盒 | 第 1 回合 | 灵气 2 | 守门小道 HP 26");
            SetTelegraph("首领预告：下回合重劈点名！点击「化劲守势」接招可触发破绽(+25%易伤)");
            SetLog("已启动单人离线沙盒：支持点击手牌、化劲守势、英雄技能（H）、结束回合（Space）与全桌红包雨（F）。");
            RefreshOfflineHandSlots();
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
            SetHeader($"[{snap.mode}·{snap.player_count}人{floorTag}] {turnTag}{vowTag}({snap.phase}) | {themeTag}{bossPart}");

            var bannerParts = new List<string>();
            if (snap.wuxing_synergy_turn) bannerParts.Add("【五行相生合击回合 +2伤/+2疗】");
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
                if (handSummaryText != null)
                {
                    string teamTag = string.IsNullOrEmpty(me.team) ? "" : $" | {me.team}队{(string.IsNullOrEmpty(me.role) ? "" : "·" + me.role)}";
                    handSummaryText.text = $"元气:{me.hp}/{me.max_hp}(甲{me.armor}) | 灵气:{me.mana}/{me.max_mana} | 道印:{me.seal_id}{teamTag} | 牌库:{me.deck_count}";
                }
                RefreshOnlineHandSlots(me.hand, me.mana);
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
                return (sp, $"{card.name}\n{card.cost}灵 {card.attack}/{card.health}", card.cost <= manaAvailable);
            });
        }

        private void RefreshOfflineHandSlots()
        {
            if (handCardButtons == null || artRegistry == null) return;
            string[] sampleIds = { "collectible-f01-minion-01", "collectible-f01-spell-01", "collectible-f02-spell-06", "system-compensation-01" };
            string[] sampleNames = { "听风剑童\n1灵 2/2", "清风一剑\n1灵 伤3", "借风换位\n4灵 映法", "借气符\n0灵 +1灵" };
            int[] sampleCosts = { 1, 1, 4, 0 };
            int count = Mathf.Min(sampleIds.Length, handCardButtons.Length);
            LayoutFannedHand(count, i => (
                artRegistry.GetSprite("cards/art/" + sampleIds[i]),
                sampleNames[i],
                sampleCosts[i] <= _offlineMana
            ));
        }

        private void LayoutFannedHand(int activeCount, Func<int, (Sprite art, string label, bool affordable)> getCardInfo)
        {
            int slots = handCardButtons.Length;
            float centerX = 0.505f;
            float spanWidth = Mathf.Min(0.46f, Mathf.Max(0.14f, activeCount * 0.088f));
            float halfW = 0.056f;
            for (int i = 0; i < slots; i++)
            {
                Button btn = handCardButtons[i];
                if (btn == null) continue;
                bool active = i < activeCount;
                btn.gameObject.SetActive(active);
                if (!active) continue;

                var info = getCardInfo(i);
                btn.interactable = true;
                float t = activeCount <= 1 ? 0f : (i / (float)(activeCount - 1)) * 2f - 1f; // -1..+1
                float xCenter = centerX + t * (spanWidth * 0.5f);
                float yLift = (1f - t * t) * 0.022f;
                var rt = btn.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(xCenter - halfW, 0.148f + yLift);
                    rt.anchorMax = new Vector2(xCenter + halfW, 0.338f + yLift);
                    rt.localRotation = Quaternion.Euler(0f, 0f, -t * Mathf.Min(8f, activeCount * 1.1f));
                }
                if (btn.targetGraphic != null)
                {
                    btn.targetGraphic.color = info.affordable ? Color.white : new Color(0.76f, 0.72f, 0.68f, 0.90f);
                }
                if (handCardLabels != null && i < handCardLabels.Length && handCardLabels[i] != null)
                {
                    handCardLabels[i].text = info.label;
                }
                if (handCardArtImages != null && i < handCardArtImages.Length && handCardArtImages[i] != null && info.art != null)
                {
                    handCardArtImages[i].sprite = info.art;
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

        public void ApplyBoardVisuals(string boardId)
        {
            if (artRegistry == null || string.IsNullOrEmpty(boardId)) return;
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

        private static void SetImageSprite(Image img, Sprite sp) { if (img != null && sp != null) img.sprite = sp; }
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
