using System;

namespace Lingfu.Platform
{
    public enum RuntimeBaseType
    {
        DesktopPc,
        NativeMobileHarmony,
        WebGlMiniGame,
        ConsoleReserved
    }

    [Serializable]
    public struct PlatformAuthTicket
    {
        public string channel;
        public string accountId;
        public string nickname;
        public string ticketToken;
    }

    [Serializable]
    public struct PlatformPurchaseResult
    {
        public bool ok;
        public string itemId;
        public string receiptId;
        public string message;
    }

    /// <summary>
    /// Unified cross-platform adapter interface isolating login, friend invite, payment,
    /// voluntary rewarded ads, cloud save, and telemetry from core card gameplay.
    /// </summary>
    public interface IPlatformService
    {
        RuntimeBaseType RuntimeBase { get; }
        string ChannelId { get; }
        bool SupportsGamepadNavigation { get; }
        bool SupportsVoluntaryRewardedAds { get; }
        bool UsesWebSocketOnly { get; }

        void Login(Action<PlatformAuthTicket> onSuccess, Action<string> onError);
        void InviteFriend(string roomCode, string message, Action<bool> onComplete);
        void PurchaseItem(string itemId, int combatBonus, bool isGacha, Action<PlatformPurchaseResult> onComplete);
        void ShowVoluntaryRewardedAd(string placementId, bool hasPermanentAdFreeCard, Action<bool, bool> onComplete);
        void SaveCloudData(string key, string jsonPayload, Action<bool> onComplete);
        void LoadCloudData(string key, Action<string> onComplete);
        void ReportEvent(string eventName, string payloadJson);
    }

    /// <summary>Client-side zero-Pay-to-Win & anti-chore redline guard.</summary>
    public static class LingfuFairPlayGuard
    {
        public static bool ValidateStoreOffer(string itemId, int combatBonus, bool isGacha, out string reason)
        {
            if (combatBonus != 0)
            {
                reason = $"Fair-play redline blocked {itemId}: combat_bonus={combatBonus} must be 0.";
                return false;
            }
            if (isGacha)
            {
                reason = $"Fair-play redline blocked {itemId}: probability power gacha is prohibited.";
                return false;
            }
            reason = "ok";
            return true;
        }
    }
}
