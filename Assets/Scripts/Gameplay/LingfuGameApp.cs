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
    /// 《灵符对弈》主客户端控制器：
    /// - 绑定 3 大运行时底座 + IPlatformService 统一接口（含 0 数值良心守卫）
    /// - 驱动 1-5 人弹性开黑房 / 单人秒开 / 1v1 PvP / 秘境共斗实时 WebSocket 对局
    /// - 本地离线可秒开 1 人试炼沙盒，在线模式全量同步权威手牌、灵气、英雄技能、首领与全队春节视觉共鸣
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
        public Text battleLogText;
        public Text handSummaryText;
        public Text fairPlayBadgeText;

        [Header("Interactive Buttons")]
        public Button btnStartElastic;
        public Button btnPlayCard;
        public Button btnHeroPower;
        public Button btnEndTurn;
        public Button btnSwitchBoard;

        public IPlatformService Platform { get; private set; }
        public ProfileResponseDto Profile { get; private set; }
        public LobbyRoomDto CurrentRoom { get; private set; }
        public BattleSnapshotDto LatestSnapshot { get; private set; }

        private string _selectedMode = "coop_raid";
        private string _selectedBoardId = "board-01";
        private string _selectedHeroId = "hero-01";
        private bool _offlineSandboxActive;
        private int _offlineTurn = 1;
        private int _offlineMana = 1;
        private int _offlineBossHp = 26;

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
                networkClient.OnSocketError += err => SetLog("联机提示：" + err + "（可点击单人离线秒开）");
            }
            if (inputController != null)
            {
                inputController.OnEndTurnRequested += OnClickEndTurn;
                inputController.OnHeroPowerRequested += OnClickHeroPower;
                inputController.OnReconnectRequested += OnClickReconnect;
                inputController.OnFireworkRequested += OnClickSendFirework;
            }
            if (btnStartElastic != null) btnStartElastic.onClick.AddListener(OnClickCreateAndStartElasticBattle);
            if (btnPlayCard != null) btnPlayCard.onClick.AddListener(OnClickPlayFirstCard);
            if (btnHeroPower != null) btnHeroPower.onClick.AddListener(OnClickHeroPower);
            if (btnEndTurn != null) btnEndTurn.onClick.AddListener(OnClickEndTurn);
            if (btnSwitchBoard != null) btnSwitchBoard.onClick.AddListener(OnClickCycleBoard);
            remoteLoader?.LoadManifest(m =>
            {
                if (m != null)
                {
                    SetLog($"CDN分包就绪：首包 {m.boot_bytes / 1024f:F1} KiB（< 4 MiB 小游戏红线），共 {m.bundles.Length} 个包。");
                }
            });

            ApplyBoardVisuals(_selectedBoardId);
            ApplyHeroAndBossPortraits(_selectedHeroId, "enemy-01");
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
                        SetHeader($"欢迎 {resp.nickname} | 灵玉:{resp.jade} | 免广卡:{(resp.ad_free_forever ? "已解锁" : "未购")} | 1-5人弹性开黑就绪");
                    }
                }, err =>
                {
                    SetHeader($"离线试炼模式就绪（未连接本地平台服：{err}）");
                });
            }, err => SetLog("平台登录提示：" + err));
        }

        public void OnClickSelectMode(string mode)
        {
            _selectedMode = string.IsNullOrEmpty(mode) ? "coop_raid" : mode;
            SetLog($"已切换模式：{_selectedMode}（1-5人弹性开战，无需硬凑固定人数）");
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
                deck_id = Profile.active_deck_id
            }, created =>
            {
                if (created == null || !created.ok || created.room == null)
                {
                    StartOfflineSoloSandbox();
                    return;
                }
                CurrentRoom = created.room;
                SetLog($"已创建 1-5 人弹性房 [{CurrentRoom.room_code}]，立即开战...");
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

        public void OnClickPlayFirstCard()
        {
            if (_offlineSandboxActive)
            {
                if (_offlineMana > 0)
                {
                    _offlineMana--;
                    _offlineBossHp = Mathf.Max(0, _offlineBossHp - 3);
                    SetLog($"[离线单人试炼] 施放清风一剑！首领剩余元气：{_offlineBossHp}（剩余灵气：{_offlineMana}）");
                    if (_offlineBossHp <= 0) SetLog("[离线单人试炼] 试炼首领伏诛！单人秒开胜利！");
                }
                else
                {
                    SetLog("[离线单人试炼] 本回合灵气已耗尽，请点击结束回合（Space）。");
                }
                return;
            }
            if (LatestSnapshot == null || Profile == null || networkClient == null) return;
            if (LatestSnapshot.phase == "mulligan")
            {
                networkClient.SendBattleAction(new ClientActionDto { type = "mulligan", replace_indices = Array.Empty<int>() });
                return;
            }
            PlayerBattleDto me = FindMe(LatestSnapshot);
            if (me == null || me.hand == null) return;
            foreach (var c in me.hand)
            {
                if (c.cost <= me.mana)
                {
                    networkClient.SendBattleAction(new ClientActionDto
                    {
                        type = "play_card",
                        hand_instance_id = c.instance_id,
                        target_id = "boss"
                    });
                    return;
                }
            }
            SetLog("当前无足够灵气可打出的手牌，可使用英雄技能或结束回合。");
        }

        public void OnClickHeroPower()
        {
            if (_offlineSandboxActive)
            {
                if (_offlineMana >= 2)
                {
                    _offlineMana -= 2;
                    _offlineBossHp = Mathf.Max(0, _offlineBossHp - 2);
                    SetLog($"[离线单人试炼] 发动剑气斩！首领剩余元气：{_offlineBossHp}");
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
                _offlineMana = Mathf.Min(10, _offlineTurn);
                SetLog($"[离线单人试炼] 进入第 {_offlineTurn} 回合，灵气成长至 {_offlineMana}。");
                return;
            }
            networkClient?.SendBattleAction(new ClientActionDto { type = "end_turn" });
        }

        public void OnClickSendFirework()
        {
            if (_offlineSandboxActive)
            {
                SetLog("[离线试炼] 燃放新春招财烟花！（纯视觉同乐，0战斗数值）");
                return;
            }
            networkClient?.SendBattleAction(new ClientActionDto { type = "send_firework" });
        }

        public void StartOfflineSoloSandbox()
        {
            _offlineSandboxActive = true;
            _offlineTurn = 1;
            _offlineMana = 2;
            _offlineBossHp = 26;
            SetHeader("离线单人秒开沙盒 | 第 1 回合 | 灵气 2 | 守门小道 HP 26");
            SetLog("已启动单人离线沙盒：可直接体验出牌、英雄技能（H）、结束回合（Space）与春节烟花（F）。");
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
            if (snap.boss != null)
            {
                ApplyHeroAndBossPortraits(_selectedHeroId, snap.boss.boss_id);
            }
            string themeTag = string.IsNullOrEmpty(snap.shared_board_theme) ? "默认道韵" : "全队共享·春节招财";
            string bossPart = snap.boss != null ? $" | 首领:{snap.boss.name} {snap.boss.hp}/{snap.boss.max_hp}(盾{snap.boss.shield})" : "";
            SetHeader($"[{snap.mode}·{snap.player_count}人] 回合{snap.turn_number}({snap.phase}) | {themeTag}{bossPart}");
            SetLog(snap.last_event);
            PlayerBattleDto me = FindMe(snap);
            if (me != null && handSummaryText != null)
            {
                var names = new List<string>();
                if (me.hand != null)
                {
                    foreach (var c in me.hand) names.Add($"{c.name}({c.cost}灵)");
                }
                handSummaryText.text = $"元气:{me.hp}/{me.max_hp}(甲{me.armor}) | 灵气:{me.mana}/{me.max_mana} | 牌库:{me.deck_count} | 手牌: {string.Join("、", names)}";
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

        private static void SetImageSprite(Image img, Sprite sp)
        {
            if (img != null && sp != null) img.sprite = sp;
        }

        private void SetHeader(string text) { if (headerStatusText != null) headerStatusText.text = text; }
        private void SetLog(string text) { if (battleLogText != null) battleLogText.text = text; }

        [Serializable] private class StartRoomPayload { public string room_code; }
        [Serializable] private class ReconnectPayload { public string room_id; }
    }
}
