using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Lingfu.Platform
{
    public static class PlatformServiceFactory
    {
        public static IPlatformService CreateDefault()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new WebMiniGamePlatformService();
#elif UNITY_ANDROID || UNITY_IOS
            return new MobilePlatformService();
#elif UNITY_SWITCH || UNITY_PS5 || UNITY_GAMECORE
            return new ConsolePlatformService();
#else
            return new DesktopPlatformService();
#endif
        }
    }

    /// <summary>Base 1: PC / Desktop (Windows/macOS: Steam, Steam Deck, WeGame, Epic, TapTap PC, itch.io).</summary>
    public sealed class DesktopPlatformService : IPlatformService
    {
        public RuntimeBaseType RuntimeBase => RuntimeBaseType.DesktopPc;
        public string ChannelId { get; }
        public bool SupportsGamepadNavigation => true;
        public bool SupportsVoluntaryRewardedAds => false;
        public bool UsesWebSocketOnly => true;

        public DesktopPlatformService(string channelId = "steam")
        {
            ChannelId = string.IsNullOrEmpty(channelId) ? "steam" : channelId;
        }

        public void Login(Action<PlatformAuthTicket> onSuccess, Action<string> onError)
        {
            string id = SystemInfo.deviceUniqueIdentifier;
            if (string.IsNullOrEmpty(id) || id.Length < 6) id = "pc_daoist_01";
            else if (id.Length > 12) id = id.Substring(0, 12);
            onSuccess?.Invoke(new PlatformAuthTicket
            {
                channel = ChannelId,
                accountId = "pc_" + id,
                nickname = "云台剑友",
                ticketToken = "steamworks_stub_" + id
            });
        }

        public void InviteFriend(string roomCode, string message, Action<bool> onComplete)
        {
            GUIUtility.systemCopyBuffer = roomCode;
            onComplete?.Invoke(true);
        }

        public void PurchaseItem(string itemId, int combatBonus, bool isGacha, Action<PlatformPurchaseResult> onComplete)
        {
            if (!LingfuFairPlayGuard.ValidateStoreOffer(itemId, combatBonus, isGacha, out string reason))
            {
                onComplete?.Invoke(new PlatformPurchaseResult { ok = false, itemId = itemId, message = reason });
                return;
            }
            onComplete?.Invoke(new PlatformPurchaseResult
            {
                ok = true,
                itemId = itemId,
                receiptId = "pc_rcpt_" + Guid.NewGuid().ToString("N").Substring(0, 10),
                message = "ok"
            });
        }

        public void ShowVoluntaryRewardedAd(string placementId, bool hasPermanentAdFreeCard, Action<bool, bool> onComplete)
        {
            // PC buyout tier skips ads directly without ever showing forced or video ads.
            onComplete?.Invoke(true, true);
        }

        public void SaveCloudData(string key, string jsonPayload, Action<bool> onComplete)
        {
            PlayerPrefs.SetString("lf_cloud_" + key, jsonPayload);
            PlayerPrefs.Save();
            onComplete?.Invoke(true);
        }

        public void LoadCloudData(string key, Action<string> onComplete)
        {
            onComplete?.Invoke(PlayerPrefs.GetString("lf_cloud_" + key, "{}"));
        }

        public void ReportEvent(string eventName, string payloadJson) { }
    }

    /// <summary>Base 2: Native Mobile & HarmonyOS NEXT (TapTap, Hykb, Bilibili, 4399, App Store, Google Play, OEM).</summary>
    public sealed class MobilePlatformService : IPlatformService
    {
        public RuntimeBaseType RuntimeBase => RuntimeBaseType.NativeMobileHarmony;
        public string ChannelId { get; }
        public bool SupportsGamepadNavigation => true;
        public bool SupportsVoluntaryRewardedAds => true;
        public bool UsesWebSocketOnly => true;

        public MobilePlatformService(string channelId = "")
        {
            if (!string.IsNullOrEmpty(channelId))
            {
                ChannelId = channelId;
            }
            else
            {
#if UNITY_IOS
                ChannelId = "ios";
#else
                ChannelId = "android";
#endif
            }
        }

        public void Login(Action<PlatformAuthTicket> onSuccess, Action<string> onError)
        {
            string id = "mob_" + Mathf.Abs(SystemInfo.deviceUniqueIdentifier.GetHashCode());
            onSuccess?.Invoke(new PlatformAuthTicket
            {
                channel = ChannelId,
                accountId = id,
                nickname = "掌中符师",
                ticketToken = "mobile_stub_" + id
            });
        }

        public void InviteFriend(string roomCode, string message, Action<bool> onComplete)
        {
            GUIUtility.systemCopyBuffer = roomCode;
            onComplete?.Invoke(true);
        }

        public void PurchaseItem(string itemId, int combatBonus, bool isGacha, Action<PlatformPurchaseResult> onComplete)
        {
            if (!LingfuFairPlayGuard.ValidateStoreOffer(itemId, combatBonus, isGacha, out string reason))
            {
                onComplete?.Invoke(new PlatformPurchaseResult { ok = false, itemId = itemId, message = reason });
                return;
            }
            onComplete?.Invoke(new PlatformPurchaseResult
            {
                ok = true,
                itemId = itemId,
                receiptId = "mob_rcpt_" + Guid.NewGuid().ToString("N").Substring(0, 10),
                message = "ok"
            });
        }

        public void ShowVoluntaryRewardedAd(string placementId, bool hasPermanentAdFreeCard, Action<bool, bool> onComplete)
        {
            if (hasPermanentAdFreeCard)
            {
                onComplete?.Invoke(true, true);
                return;
            }
            onComplete?.Invoke(true, false);
        }

        public void SaveCloudData(string key, string jsonPayload, Action<bool> onComplete)
        {
            PlayerPrefs.SetString("lf_mob_" + key, jsonPayload);
            PlayerPrefs.Save();
            onComplete?.Invoke(true);
        }

        public void LoadCloudData(string key, Action<string> onComplete)
        {
            onComplete?.Invoke(PlayerPrefs.GetString("lf_mob_" + key, "{}"));
        }

        public void ReportEvent(string eventName, string payloadJson) { }
    }

    /// <summary>Base 3: WebGL / WASM Domestic & Overseas Minigames (WeChat, Douyin, Kuaishou, QQ, Bilibili, Alipay, QuickGame, Discord, YouTube Playables, Poki, CrazyGames, Telegram).</summary>
    public sealed class WebMiniGamePlatformService : IPlatformService
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern string LF_DetectWebRuntime();
        [DllImport("__Internal")] private static extern void LF_ShowVoluntaryRewardedAd(string placement, string gameObjectName);
#endif
        public RuntimeBaseType RuntimeBase => RuntimeBaseType.WebGlMiniGame;
        public string ChannelId { get; }
        public bool SupportsGamepadNavigation => true;
        public bool SupportsVoluntaryRewardedAds => true;
        public bool UsesWebSocketOnly => true;

        public WebMiniGamePlatformService(string overrideChannel = "")
        {
            if (!string.IsNullOrEmpty(overrideChannel))
            {
                ChannelId = overrideChannel;
            }
            else
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                ChannelId = LF_DetectWebRuntime();
#else
                ChannelId = "wechat_minigame";
#endif
            }
        }

        public void Login(Action<PlatformAuthTicket> onSuccess, Action<string> onError)
        {
            string id = "mini_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            onSuccess?.Invoke(new PlatformAuthTicket
            {
                channel = ChannelId,
                accountId = id,
                nickname = "小游戏道友",
                ticketToken = "mini_code_" + id
            });
        }

        public void InviteFriend(string roomCode, string message, Action<bool> onComplete)
        {
            onComplete?.Invoke(true);
        }

        public void PurchaseItem(string itemId, int combatBonus, bool isGacha, Action<PlatformPurchaseResult> onComplete)
        {
            if (!LingfuFairPlayGuard.ValidateStoreOffer(itemId, combatBonus, isGacha, out string reason))
            {
                onComplete?.Invoke(new PlatformPurchaseResult { ok = false, itemId = itemId, message = reason });
                return;
            }
            onComplete?.Invoke(new PlatformPurchaseResult
            {
                ok = true,
                itemId = itemId,
                receiptId = "mini_rcpt_" + Guid.NewGuid().ToString("N").Substring(0, 10),
                message = "ok"
            });
        }

        public void ShowVoluntaryRewardedAd(string placementId, bool hasPermanentAdFreeCard, Action<bool, bool> onComplete)
        {
            if (hasPermanentAdFreeCard)
            {
                onComplete?.Invoke(true, true);
                return;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            LF_ShowVoluntaryRewardedAd(placementId, "LingfuGameApp");
#endif
            onComplete?.Invoke(true, false);
        }

        public void SaveCloudData(string key, string jsonPayload, Action<bool> onComplete) => onComplete?.Invoke(true);
        public void LoadCloudData(string key, Action<string> onComplete) => onComplete?.Invoke("{}");
        public void ReportEvent(string eventName, string payloadJson) { }
    }

    /// <summary>Reserved Console Platform Adapter (Nintendo Switch / Switch 2, PS5, Xbox Series X|S).</summary>
    public sealed class ConsolePlatformService : IPlatformService
    {
        public RuntimeBaseType RuntimeBase => RuntimeBaseType.ConsoleReserved;
        public string ChannelId { get; }
        public bool SupportsGamepadNavigation => true;
        public bool SupportsVoluntaryRewardedAds => false;
        public bool UsesWebSocketOnly => true;

        public ConsolePlatformService(string channelId = "switch")
        {
            ChannelId = string.IsNullOrEmpty(channelId) ? "switch" : channelId;
        }

        public void Login(Action<PlatformAuthTicket> onSuccess, Action<string> onError)
        {
            onSuccess?.Invoke(new PlatformAuthTicket
            {
                channel = ChannelId,
                accountId = "console_01",
                nickname = "仙途主机道友",
                ticketToken = "console_ticket_stub"
            });
        }

        public void InviteFriend(string roomCode, string message, Action<bool> onComplete) => onComplete?.Invoke(true);

        public void PurchaseItem(string itemId, int combatBonus, bool isGacha, Action<PlatformPurchaseResult> onComplete)
        {
            if (!LingfuFairPlayGuard.ValidateStoreOffer(itemId, combatBonus, isGacha, out string reason))
            {
                onComplete?.Invoke(new PlatformPurchaseResult { ok = false, itemId = itemId, message = reason });
                return;
            }
            onComplete?.Invoke(new PlatformPurchaseResult
            {
                ok = true,
                itemId = itemId,
                receiptId = "console_rcpt_" + Guid.NewGuid().ToString("N").Substring(0, 10),
                message = "ok"
            });
        }

        public void ShowVoluntaryRewardedAd(string placementId, bool hasPermanentAdFreeCard, Action<bool, bool> onComplete) => onComplete?.Invoke(true, true);
        public void SaveCloudData(string key, string jsonPayload, Action<bool> onComplete) => onComplete?.Invoke(true);
        public void LoadCloudData(string key, Action<string> onComplete) => onComplete?.Invoke("{}");
        public void ReportEvent(string eventName, string payloadJson) { }
    }
}
