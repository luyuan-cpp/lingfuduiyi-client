using System;

namespace Lingfu.Network
{
    // Strictly flat JsonUtility-compatible DTOs matching lf-lobby & lf-battle (v3 full gameplay + meta loops).

    [Serializable]
    public class LoginRequestDto
    {
        public string account_id;
        public string nickname;
        public string channel;
    }

    [Serializable]
    public class DeckDto
    {
        public string deck_id;
        public string name;
        public string faction;
        public string hero_id;
        public string[] card_ids;
    }

    [Serializable]
    public class LoadoutPresetDto
    {
        public int slot;
        public string name;
        public string deck_id;
        public string seal_id;
        public string formation_id;
    }

    [Serializable]
    public class WeeklyAffixDto
    {
        public int week_index;
        public string element;
        public string id;
        public string name;
        public string positive;
        public string counterplay;
    }

    [Serializable]
    public class PassProgressDto
    {
        public string volume_id;
        public bool owned;
        public int xp;
        public int[] claimed_tiers;
        public bool expires;
    }

    [Serializable]
    public class TowerProgressDto
    {
        public int week_bucket;
        public bool run_active;
        public int run_id;
        public int current_floor;
        public int run_total_turns;
        public string[] active_sigil_ids;
        public string[] pending_offer_sigil_ids;
        public string[] run_deck_card_ids;
        public string[] refined_card_ids;
        public string[] pending_card_offers;
        public bool deck_action_available;
        public int removed_count;
        public int weekly_cleared_mask;
        public int weekly_best_floor;
        public int weekly_best_turns;
    }

    [Serializable]
    public class TowerSigilDto
    {
        public string id;
        public string name;
        public string element;
        public int tier;
        public string tier_name;
        public bool run_only;
        public int combat_bonus;
        public string effect_desc;
    }

    [Serializable]
    public class TowerLeaderboardEntryDto
    {
        public int rank;
        public string player_id;
        public string nickname;
        public string formation_id;
        public int total_turns;
        public string[] active_sigil_ids;
        public string cleared_at;
    }

    [Serializable]
    public class TowerStateResponseDto
    {
        public bool ok;
        public TowerProgressDto tower;
        public int max_floors;
        public TowerSigilDto[] sigils;
        public TowerLeaderboardEntryDto[] leaderboard;
        public int combat_bonus;
    }

    [Serializable]
    public class TowerLeaderboardResponseDto
    {
        public bool ok;
        public int week_bucket;
        public TowerLeaderboardEntryDto[] entries;
    }

    [Serializable]
    public class MailMessageDto
    {
        public string mail_id;
        public string title;
        public string body;
        public string sender;
        public string kind;
        public string room_code;
        public int reward_packs;
        public int reward_dust;
        public int reward_jade;
        public bool claimed;
        public string created_at;
    }

    [Serializable]
    public class MailListResponseDto
    {
        public bool ok;
        public MailMessageDto[] mails;
        public int unclaimed_count;
    }

    [Serializable]
    public class MailClaimResponseDto
    {
        public bool ok;
        public int claimed_count;
        public int packs_added;
        public int dust_added;
        public int jade_added;
        public int free_packs;
        public int dust;
        public int jade;
        public int combat_bonus;
    }

    [Serializable]
    public class RevealedPackCardDto
    {
        public string card_id;
        public string name;
        public string faction;
        public string rarity;
        public string art_path;
        public string lore;
        public bool is_surplus;
        public int dust_converted;
    }

    [Serializable]
    public class PackOpenResponseDto
    {
        public bool ok;
        public string pack_style;
        public bool paid_gacha;
        public int combat_bonus;
        public RevealedPackCardDto[] revealed_cards;
        public int surplus_dust;
        public int free_packs_left;
        public int dust;
    }

    [Serializable]
    public class TutorialStageDto
    {
        public int stage;
        public string title;
        public string board_id;
        public string boss_id;
        public string objective;
        public int reward_packs;
        public int reward_dust;
        public int combat_bonus;
        public bool completed;
    }

    [Serializable]
    public class TutorialProgressResponseDto
    {
        public bool ok;
        public int cleared_mask;
        public int[] completed_stages;
        public TutorialStageDto[] stages;
    }

    [Serializable]
    public class TutorialCompleteResponseDto
    {
        public bool ok;
        public int stage;
        public bool already_completed;
        public int packs_added;
        public int dust_added;
        public int cleared_mask;
        public int free_packs;
        public int dust;
        public int combat_bonus;
    }

    [Serializable]
    public class FriendEntryDto
    {
        public string player_id;
        public string nickname;
        public int rating;
        public string active_deck_id;
    }

    [Serializable]
    public class FriendRequestDto
    {
        public string request_id;
        public string from_player_id;
        public string from_nickname;
        public string to_player_id;
        public string status;
        public string created_at;
    }

    [Serializable]
    public class FriendsListResponseDto
    {
        public bool ok;
        public FriendEntryDto[] friends;
        public FriendRequestDto[] incoming_requests;
    }

    [Serializable]
    public class RankLeaderboardEntryDto
    {
        public int rank;
        public string player_id;
        public string nickname;
        public int rating;
        public int matches_won;
        public int matches_played;
    }

    [Serializable]
    public class RankLeaderboardResponseDto
    {
        public bool ok;
        public RankLeaderboardEntryDto[] entries;
        public int combat_bonus;
    }

    [Serializable]
    public class ProfileResponseDto
    {
        public bool ok;
        public string player_id;
        public string nickname;
        public string channel;
        public string platform_tier;
        public string token;
        public int jade;
        public int dust;
        public int rating;
        public int free_packs;
        public int tutorial_cleared_mask;
        public int unclaimed_mail_count;
        public bool ad_free_forever;
        public int ad_week_remaining;
        public bool light_card_active;
        public int light_trial_remaining;
        public string active_deck_id;
        public string active_seal_id;
        public string active_formation_id;
        public int active_loadout_slot;
        public LoadoutPresetDto[] loadouts;
        public DeckDto[] decks;
        public string[] owned_items;
        public string active_pass_volume_id;
        public PassProgressDto[] pass_volumes;
        public TowerProgressDto tower;
        public int cloud_save_version;
        public int reservoir_balance;
        public int season_points;
        public WeeklyAffixDto weekly_affix;
        public int combat_bonus;
    }

    [Serializable]
    public class RoomCreateRequestDto
    {
        public string mode;
        public string board_id;
        public string boss_id;
        public string hero_id;
        public string deck_id;
        public bool enable_prep;
        public int ban_slots;
    }

    [Serializable]
    public class RoomMemberDto
    {
        public string player_id;
        public string nickname;
        public string hero_id;
        public string deck_id;
        public bool ready;
        public bool is_host;
        public string battle_token;
    }

    [Serializable]
    public class PartyResonanceDto
    {
        public bool active;
        public string shared_board_theme;
        public string shared_fx_skin;
        public string shared_by_nickname;
        public int combat_bonus;
    }

    [Serializable]
    public class LobbyRoomDto
    {
        public string room_id;
        public string room_code;
        public string mode;
        public string board_id;
        public string boss_id;
        public int min_players;
        public int max_players;
        public string status;
        public bool enable_prep;
        public int ban_slots;
        public string host_formation_id;
        public int tower_floor;
        public int tower_run_id;
        public string[] tower_sigil_ids;
        public string battle_ws_url;
        public RoomMemberDto[] members;
        public PartyResonanceDto party_resonance;
    }

    [Serializable]
    public class RoomResponseDto
    {
        public bool ok;
        public LobbyRoomDto room;
    }

    [Serializable]
    public class ReconnectResponseDto
    {
        public bool ok;
        public string room_id;
        public string battle_ws_url;
        public string player_id;
        public string battle_token;
    }

    [Serializable]
    public class CardInstanceDto
    {
        public string instance_id;
        public string card_id;
        public string name;
        public string type;
        public int cost;
        public int attack;
        public int health;
        public int max_health;
        public int durability;
        public bool taunt;
        public bool rush;
        public bool refined;
        public bool can_attack;
        public string effect;
        public string art_path;
        public string lore;
        public string voice_line;
    }

    [Serializable]
    public class PlayerBattleDto
    {
        public string player_id;
        public string nickname;
        public string hero_id;
        public string hero_name;
        public string hero_power_name;
        public bool hero_power_used;
        public string team;
        public string role;
        public bool vow_doubled;
        public string seal_id;
        public string formation_id;
        public string card_frame_id;
        public string finisher_id;
        public string table_pet_id;
        public bool prep_locked;
        public bool guard_active;
        public bool is_ai;
        public bool connected;
        public int hp;
        public int max_hp;
        public int armor;
        public int mana;
        public int max_mana;
        public int relic_attack;
        public int relic_durability;
        public int deck_count;
        public int hand_count;
        public bool mulligan_done;
        public bool turn_ended;
        public bool alive;
        public int damage_dealt;
        public int cards_played;
        public int fireworks_used;
        public CardInstanceDto[] hand;
        public CardInstanceDto[] board;
    }

    [Serializable]
    public class BossDto
    {
        public string boss_id;
        public string name;
        public string title;
        public int hp;
        public int max_hp;
        public int shield;
        public int base_atk;
        public string intent;
        public string telegraph_kind;
        public string telegraph_target_id;
        public bool exposed;
        public int exposed_bonus_pct;
        public bool escort_alive;
        public int escort_hp;
        public int escort_max_hp;
        public CardInstanceDto[] minions;
    }

    [Serializable]
    public class AdventureOptionDto
    {
        public string option_id;
        public string title;
        public string desc;
    }

    [Serializable]
    public class AITurnStepDto
    {
        public string actor_name;
        public string action;
        public string summary;
        public string fx_key;
        public int delay_ms;
    }

    [Serializable]
    public class BattleSnapshotDto
    {
        public string type;
        public string room_id;
        public string room_code;
        public string mode;
        public string phase;
        public string board_id;
        public string active_formation_id;
        public string current_stance;
        public bool wuxing_synergy_turn;
        public int ban_slots;
        public string[] banned_card_ids;
        public string shared_board_theme;
        public string shared_fx_skin;
        public string triggered_finisher_id;
        public string last_celebration_banner;
        public string last_fx_key;
        public int tower_floor;
        public string[] tower_sigil_ids;
        public string weekly_affix_name;
        public string custom_pve_code;
        public string custom_pve_name;
        public int vow_multiplier;
        public int max_turns;
        public string ghost_opponent_name;
        public int ghost_win_tier;
        public string puzzle_id;
        public string puzzle_title;
        public string puzzle_hint;
        public int turn_number;
        public string active_player_id;
        public int player_count;
        public string winner_team;
        public string last_event;
        public int firework_count;
        public bool adventure_active;
        public int adventure_rerolls;
        public AdventureOptionDto[] adventure_options;
        public AITurnStepDto[] ai_turn_steps;
        public BossDto boss;
        public PlayerBattleDto[] players;
        public int combat_bonus;
    }

    [Serializable]
    public class ClientActionDto
    {
        public string type;
        public int[] replace_indices;
        public string hand_instance_id;
        public string attacker_id;
        public string target_id;
        public string option_id;
        public string seal_id;
        public string formation_id;
        public string[] ban_card_ids;
        public string celebration_id;
    }

    [Serializable]
    public class CardCatalogEntryDto
    {
        public string id;
        public string name;
        public string faction;
        public string type;
        public string rarity;
        public bool collectible;
        public int cost;
        public int attack;
        public int health;
        public string art_path;
        public string lore;
        public string voice_line;
        public int combat_bonus;
    }

    [Serializable]
    public class CardCatalogDto
    {
        public string schema;
        public int total_cards;
        public CardCatalogEntryDto[] cards;
    }

    [Serializable]
    public class CdnBundleEntryDto
    {
        public string name;
        public string zip_file;
        public long bytes;
        public int file_count;
        public string sha256;
        public bool is_boot_package;
    }

    [Serializable]
    public class CustomPVETemplateDto
    {
        public string template_id;
        public string share_code;
        public string name;
        public string creator_nickname;
        public string boss_id;
        public int boss_hp_pct;
        public int boss_atk_pct;
        public string boss_personality;
        public int feint_rate_pct;
        public bool enable_free_llm_advisor;
        public bool enable_spring_easter_egg;
        public int plays_count;
    }

    [Serializable]
    public class PVETemplateListResponseDto
    {
        public bool ok;
        public CustomPVETemplateDto[] templates;
        public CustomPVETemplateDto lookup_template;
        public int combat_bonus;
    }

    [Serializable]
    public class CdnManifestDto
    {
        public string schema;
        public string build_theme;
        public string primary_theme;
        public string[] builtin_themes;
        public string build_orientation;
        public string cdn_base_url;
        public long boot_bytes;
        public long boot_limit_bytes;
        public CdnBundleEntryDto[] bundles;
    }

    [Serializable]
    public class ThemeDeliveryEntryDto
    {
        public string theme_id;
        public string display_name;
        public int priority;
        public bool builtin;
        public string source_url;
        public string landscape_zip;
        public long landscape_bytes;
        public string landscape_sha256;
        public string portrait_zip;
        public long portrait_bytes;
        public string portrait_sha256;
    }

    [Serializable]
    public class ThemeDeliveryConfigDto
    {
        public string schema;
        public string primary_theme;
        public string[] builtin_themes;
        public string build_orientation;
        public bool allow_runtime_download;
        public string cdn_base_url;
        public ThemeDeliveryEntryDto[] themes;
    }

    [Serializable]
    public class DraftRunDto
    {
        public int run_id;
        public bool active;
        public string mode;
        public string hero_id;
        public string faction;
        public int picks_needed;
        public string[] picked_card_ids;
        public string[] current_offers;
        public int wins;
        public int losses;
        public int max_wins;
        public int max_losses;
        public string last_room_id;
        public int best_wins;
        public int runs_completed;
    }

    [Serializable]
    public class DraftStateResponseDto
    {
        public bool ok;
        public DraftRunDto draft;
        public int ghost_pool_size;
        public int entry_fee;
        public int combat_bonus;
    }

    [Serializable]
    public class GhostOpponentDto
    {
        public string nickname;
        public string source_player_name;
        public string hero_id;
        public string faction;
        public string seal_id;
        public string formation_id;
        public int win_tier;
    }

    [Serializable]
    public class DraftLaunchResponseDto
    {
        public bool ok;
        public LobbyRoomDto room;
        public GhostOpponentDto ghost_opponent;
        public int draft_run_id;
        public int combat_bonus;
    }

    [Serializable]
    public class PuzzleDefDto
    {
        public string puzzle_id;
        public string share_code;
        public string title;
        public string difficulty;
        public string hint;
        public string board_id;
        public string hero_id;
        public int player_hp;
        public int player_mana;
        public string enemy_name;
        public int enemy_hp;
        public int enemy_shield;
        public int turn_limit;
        public bool cleared;
        public int combat_bonus;
    }

    [Serializable]
    public class PuzzleListResponseDto
    {
        public bool ok;
        public PuzzleDefDto[] builtin_puzzles;
        public PuzzleDefDto[] custom_puzzles;
        public bool unlimited_retry;
        public bool no_stamina_wall;
        public int combat_bonus;
    }

    [Serializable]
    public class PuzzleLaunchResponseDto
    {
        public bool ok;
        public LobbyRoomDto room;
        public PuzzleDefDto puzzle;
        public int combat_bonus;
    }
}
