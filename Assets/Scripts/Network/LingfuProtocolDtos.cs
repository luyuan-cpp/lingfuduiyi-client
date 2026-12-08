using System;

namespace Lingfu.Network
{
    // Strictly flat JsonUtility-compatible DTOs matching lf-lobby & lf-battle (v2 with Xuanming tacticals & high-ROI 0-P2W cosmetics).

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
        public string weekly_affix_name;
        public int turn_number;
        public string active_player_id;
        public int player_count;
        public string winner_team;
        public string last_event;
        public int firework_count;
        public bool adventure_active;
        public int adventure_rerolls;
        public AdventureOptionDto[] adventure_options;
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
    public class CdnManifestDto
    {
        public string schema;
        public long boot_bytes;
        public long boot_limit_bytes;
        public CdnBundleEntryDto[] bundles;
    }
}
