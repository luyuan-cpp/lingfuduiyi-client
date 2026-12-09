using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Lingfu.Art;
using Lingfu.InputSystemBridge;
using Lingfu.Network;
using Lingfu.Platform;
using UnityEngine;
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

        [Header("5-Tab Navigation")]
        public Button[] tabButtons;        // 0:对弈 1:收藏构筑 2:幻境教学 3:良心阁开包 4:社交榜单
        public GameObject[] tabPanels;     // Panel 1..4 overlay roots (Tab 0 shows live battle board)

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

        [Header("Playable Hand Card Slots (4 visible quick slots)")]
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

        private static readonly string[] ModesCycle = { "coop_raid", "escort_rescue", "stance_shift", "duel_pvp" };
        private static readonly string[] FxPreviewCycle = { "attack", "spell_sword", "spell_talisman", "spell_alchemy", "shield", "heal", "pack_open", "victory" };
        private int _modeIndex;
        private int _fxPreviewIndex;
        private string _selectedMode = "coop_raid";
        private string _selectedBoardId = "board-01";
        private string _selectedHeroId = "hero-01";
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
            if (artRegistry == null)
            {
                artRegistry = Resources.Load<LingfuArtRegistry>("LingfuArtRegistry");
            }
            if (artRegistry != null) artRegistry.RebuildIndex();
            if (fxAnimator != null && fxAnimator.artRegistry == null) fxAnimator.artRegistry = artRegistry;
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

            remoteLoader?.LoadManifest(m =>
            {
                if (m != null)
                {
                    SetLog($"CDN分包就绪：首包 {m.boot_bytes / 1024f:F1} KiB（< 4 MiB 红线），共 {m.bundles.Length} 个包 · 31套FX帧动画就绪。");
                }
            });

            LoadLocalCardCatalog();
            ApplyBoardVisuals(_selectedBoardId);
            ApplyHeroAndBossPortraits(_selectedHeroId, "enemy-01");
            RefreshOfflineHandSlots();
            SelectTab(0);
            AutoLoginOnline();
        }

        public void SelectTab(int index)
        {
            ActiveTabIndex = index;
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
#endif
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
            collectionCardDetailText.text =
                $"【{_catalogIndex + 1}/{_catalogCards.Length}】{c.name}（{c.faction} · {c.rarity} · {c.cost}灵 {c.attack}/{c.health}）\n" +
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
                    if (towerStatusText != null)
                    {
                        towerStatusText.text =
                            $"《五行幻境》第 {resp.tower.current_floor}/{resp.max_floors} 层 | 轮次#{resp.tower.run_id} | 累计回合:{resp.tower.run_total_turns}\n" +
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
                    fxAnimator?.Play(_offlineBossHp <= 0 ? "victory" : "spell_sword");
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

        public void OnClickDefendGuard()
        {
            if (_offlineSandboxActive)
            {
                if (_offlineMana >= 1)
                {
                    _offlineMana--;
                    _offlineGuardActive = true;
                    fxAnimator?.Play("shield");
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
            SetHeader("离线单人秒开沙盒 | 第 1 回合 | 灵气 2 | 守门小道 HP 26");
            SetTelegraph("首领预告：下回合重劈点名！点击「化劲守势」接招可触发破绽(+25%易伤)");
            SetLog("已启动单人离线沙盒：支持点击手牌、化劲守势、英雄技能（H）、结束回合（Space）与全桌红包雨（F）。");
            RefreshOfflineHandSlots();
        }

        private void HandleWsConnected()
        {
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
                }
            }

            string themeTag = string.IsNullOrEmpty(snap.shared_board_theme) ? "默认道韵" : "全队共享·春节招财";
            string floorTag = snap.tower_floor > 0 ? $" · 幻境第{snap.tower_floor}层" : "";
            string bossPart = snap.boss != null ? $" | 首领:{snap.boss.name} {snap.boss.hp}/{snap.boss.max_hp}(盾{snap.boss.shield})" : "";
            SetHeader($"[{snap.mode}·{snap.player_count}人{floorTag}] 回合{snap.turn_number}({snap.phase}) | {themeTag}{bossPart}");

            var bannerParts = new List<string>();
            if (snap.wuxing_synergy_turn) bannerParts.Add("【五行相生合击回合 +2伤/+2疗】");
            if (!string.IsNullOrEmpty(snap.current_stance)) bannerParts.Add("当前易势:" + snap.current_stance);
            if (snap.boss != null)
            {
                if (snap.boss.exposed) bannerParts.Add("【首领破绽 +25%易伤】");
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
                    handSummaryText.text = $"元气:{me.hp}/{me.max_hp}(甲{me.armor}) | 灵气:{me.mana}/{me.max_mana} | 道印:{me.seal_id} | 牌库:{me.deck_count}";
                }
                RefreshOnlineHandSlots(me.hand);
            }
        }

        private IEnumerator PlayAITurnStepsCoroutine(AITurnStepDto[] steps, string finalEvent)
        {
            for (int i = 0; i < steps.Length; i++)
            {
                var st = steps[i];
                if (st == null) continue;
                if (!string.IsNullOrEmpty(st.summary)) SetLog(st.summary);
                if (!string.IsNullOrEmpty(st.fx_key)) fxAnimator?.Play(st.fx_key);
                float sec = Mathf.Clamp(st.delay_ms, 250, 900) / 1000f;
                yield return new WaitForSeconds(sec);
            }
            if (!string.IsNullOrEmpty(finalEvent)) SetLog(finalEvent);
            _aiPacingCoroutine = null;
        }

        private void RefreshOnlineHandSlots(CardInstanceDto[] hand)
        {
            if (handCardButtons == null) return;
            for (int i = 0; i < handCardButtons.Length; i++)
            {
                bool hasCard = hand != null && i < hand.Length;
                if (handCardButtons[i] != null) handCardButtons[i].interactable = hasCard;
                if (handCardLabels != null && i < handCardLabels.Length && handCardLabels[i] != null)
                {
                    handCardLabels[i].text = hasCard ? $"{hand[i].name}\n{hand[i].cost}灵 {hand[i].attack}/{hand[i].health}" : "空手牌槽";
                }
                if (handCardArtImages != null && i < handCardArtImages.Length && handCardArtImages[i] != null && artRegistry != null && hasCard)
                {
                    string key = hand[i].art_path.Replace(".jpg", "").Replace(".png", "");
                    Sprite sp = artRegistry.GetSprite(key);
                    if (sp != null) handCardArtImages[i].sprite = sp;
                }
            }
        }

        private void RefreshOfflineHandSlots()
        {
            if (handCardLabels == null || handCardArtImages == null || artRegistry == null) return;
            string[] sampleIds = { "collectible-f01-minion-01", "collectible-f01-spell-01", "collectible-f02-spell-06", "system-compensation-01" };
            string[] sampleNames = { "听风剑童\n1灵 2/2", "清风一剑\n1灵 伤3", "借风换位\n4灵 映法", "借气符\n0灵 +1灵" };
            for (int i = 0; i < handCardLabels.Length && i < sampleIds.Length; i++)
            {
                if (handCardLabels[i] != null) handCardLabels[i].text = sampleNames[i];
                if (handCardArtImages[i] != null)
                {
                    Sprite sp = artRegistry.GetSprite("cards/art/" + sampleIds[i]);
                    if (sp != null) handCardArtImages[i].sprite = sp;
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
            SetImageSprite(heroPortraitImage, artRegistry.GetSprite($"characters/{heroId}/avatar-512"));
            SetImageSprite(bossPortraitImage, artRegistry.GetSprite($"characters/{bossId}/avatar-512"));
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
