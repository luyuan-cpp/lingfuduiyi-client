using System;
using System.Collections.Generic;
using Lingfu.Art;
using Lingfu.InputSystemBridge;
using Lingfu.Network;
using Lingfu.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace Lingfu.Gameplay
{
    /// <summary>
    /// 《灵符对弈》全栈跨端客户端主控：
    /// - 绑定 3 大运行时底座 + IPlatformService 统一接口（含 0 数值良心守卫）
    /// - 驱动 1-5 人弹性秘境共斗 / 1v1 PvP / 公平轮换《灵侍·法术易势》《护卫救援》
    /// - 渲染可点击手牌卡槽（带卡图与人物台词）、首领提前一整轮点名预告条、化劲守势、免费道印/阵法与招财桌宠/红包雨同乐
    /// </summary>
    public sealed class LingfuGameApp : MonoBehaviour
    {
        [Header("Core Services")]
        public LingfuArtRegistry artRegistry;
        public LingfuNetworkClient networkClient;
        public LingfuRemoteAssetLoader remoteLoader;
        public LingfuUnifiedInputController inputController;

        [Header("Layered Board & HUD")]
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

        [Header("Interactive Buttons")]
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

        public IPlatformService Platform { get; private set; }
        public ProfileResponseDto Profile { get; private set; }
        public LobbyRoomDto CurrentRoom { get; private set; }
        public BattleSnapshotDto LatestSnapshot { get; private set; }

        private static readonly string[] ModesCycle = { "coop_raid", "escort_rescue", "stance_shift", "duel_pvp" };
        private int _modeIndex;
        private string _selectedMode = "coop_raid";
        private string _selectedBoardId = "board-01";
        private string _selectedHeroId = "hero-01";
        private bool _offlineSandboxActive;
        private int _offlineTurn = 1;
        private int _offlineMana = 2;
        private int _offlineBossHp = 26;
        private bool _offlineGuardActive;
        private bool _offlineBossExposed;

        private void Awake()
        {
            Platform = PlatformServiceFactory.CreateDefault();
            if (artRegistry == null)
            {
                artRegistry = Resources.Load<LingfuArtRegistry>("LingfuArtRegistry");
            }
            if (artRegistry != null) artRegistry.RebuildIndex();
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

            remoteLoader?.LoadManifest(m =>
            {
                if (m != null)
                {
                    SetLog($"CDN分包就绪：首包 {m.boot_bytes / 1024f:F1} KiB（< 4 MiB 红线），共 {m.bundles.Length} 个包。");
                }
            });

            ApplyBoardVisuals(_selectedBoardId);
            ApplyHeroAndBossPortraits(_selectedHeroId, "enemy-01");
            RefreshOfflineHandSlots();
            AutoLoginOnline();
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
                        networkClient.authToken = resp.token;
                        SetHeader($"欢迎 {resp.nickname} | 灵玉:{resp.jade} | 道印:{resp.active_seal_id} | 阵法:{resp.active_formation_id} | 1-5人随时开战");
                    }
                }, err =>
                {
                    SetHeader($"离线试炼模式就绪（未连接本地平台服：{err}）");
                });
            }, err => SetLog("平台登录提示：" + err));
        }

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
                string expText = _offlineBossExposed ? "化劲成功！首领露出破绽(+25%易伤)！" : "首领下回合点名重劈，可提前化劲守势！";
                SetTelegraph($"[离线第{_offlineTurn}回合] {expText}");
                SetLog($"[离线试炼] 进入第 {_offlineTurn} 回合，灵气 {_offlineMana}。{expText}");
                return;
            }
            networkClient?.SendBattleAction(new ClientActionDto { type = "end_turn" });
        }

        public void OnClickTablePet()
        {
            SetLog("招财三足金蟾吐出一串亮晶晶的铜钱，摇尾喝彩！（纯外观桌宠，0战斗数值）");
        }

        public void OnClickRedPacketRain()
        {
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

            string themeTag = string.IsNullOrEmpty(snap.shared_board_theme) ? "默认道韵" : "全队共享·春节招财";
            string bossPart = snap.boss != null ? $" | 首领:{snap.boss.name} {snap.boss.hp}/{snap.boss.max_hp}(盾{snap.boss.shield})" : "";
            SetHeader($"[{snap.mode}·{snap.player_count}人] 回合{snap.turn_number}({snap.phase}) | {themeTag}{bossPart}");

            // Boss Telegraph / Stance / Wuxing Synergy / Escort Rescue Banner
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

            SetLog(snap.last_event);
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

        private void RefreshOnlineHandSlots(CardInstanceDto[] hand)
        {
            if (handCardButtons == null) return;
            for (int i = 0; i < handCardButtons.Length; i++)
            {
                bool hasCard = hand != null && i < hand.Length;
                if (handCardButtons[i] != null) handCardButtons[i].interactable = hasCard;
                if (handCardLabels != null && i < handCardLabels.Length && handCardLabels[i] != null)
                {
                    if (hasCard)
                    {
                        var c = hand[i];
                        handCardLabels[i].text = $"{c.name}\n{c.cost}灵 {c.attack}/{c.health}";
                    }
                    else
                    {
                        handCardLabels[i].text = "空手牌槽";
                    }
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

        [Serializable] private class StartRoomPayload { public string room_code; }
        [Serializable] private class ReconnectPayload { public string room_id; }
    }
}
