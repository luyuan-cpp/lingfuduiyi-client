mergeInto(LibraryManager.library, {
  // Auto-detect domestic & overseas WebGL / Minigame container runtime.
  LF_DetectWebRuntime: function () {
    var runtime = "webgl_browser";
    try {
      if (typeof wx !== "undefined" && typeof wx.connectSocket === "function") runtime = "wechat_minigame";
      else if (typeof tt !== "undefined" && typeof tt.connectSocket === "function") runtime = "douyin_minigame";
      else if (typeof ks !== "undefined" && typeof ks.connectSocket === "function") runtime = "kuaishou_minigame";
      else if (typeof qq !== "undefined" && typeof qq.connectSocket === "function") runtime = "qq_minigame";
      else if (typeof bl !== "undefined" && typeof bl.connectSocket === "function") runtime = "bilibili_minigame";
      else if (typeof my !== "undefined" && typeof my.connectSocket === "function") runtime = "alipay_minigame";
      else if (typeof qg !== "undefined") runtime = "quickgame";
      else if (typeof window !== "undefined") {
        if (window.DiscordSDK) runtime = "discord";
        else if (window.ytgame) runtime = "youtube_playables";
        else if (window.PokiSDK) runtime = "poki";
        else if (window.CrazyGames) runtime = "crazygames";
        else if (window.Telegram && window.Telegram.WebApp) runtime = "telegram";
      }
    } catch (e) {}
    var len = lengthBytesUTF8(runtime) + 1;
    var buf = _malloc(len);
    stringToUTF8(runtime, buf, len);
    return buf;
  },

  // Unified WSS/WS bridge supporting wx.connectSocket / tt.connectSocket / ks / qq / my / standard WebSocket.
  LF_WsConnect: function (urlPtr, gameObjectPtr) {
    var url = UTF8ToString(urlPtr);
    var go = UTF8ToString(gameObjectPtr);
    if (!window.__lfWs) window.__lfWs = { socket: null, kind: "none" };
    if (window.__lfWs.socket) {
      try { window.__lfWs.socket.close(); } catch (e) {}
      window.__lfWs.socket = null;
    }

    var notify = function (method, payload) {
      if (typeof SendMessage === "function") SendMessage(go, method, payload || "");
    };

    var mini = (typeof wx !== "undefined" && wx.connectSocket) ? wx
      : (typeof tt !== "undefined" && tt.connectSocket) ? tt
      : (typeof ks !== "undefined" && ks.connectSocket) ? ks
      : (typeof qq !== "undefined" && qq.connectSocket) ? qq
      : (typeof bl !== "undefined" && bl.connectSocket) ? bl
      : (typeof my !== "undefined" && my.connectSocket) ? my
      : null;

    if (mini) {
      var task = mini.connectSocket({ url: url });
      window.__lfWs = { socket: task, kind: "mini" };
      if (task && task.onOpen) task.onOpen(function () { notify("OnWebSocketOpen", ""); });
      if (task && task.onMessage) task.onMessage(function (res) { notify("OnWebSocketMessage", (res && res.data) ? String(res.data) : ""); });
      if (task && task.onClose) task.onClose(function () { notify("OnWebSocketClose", "closed"); });
      if (task && task.onError) task.onError(function (err) { notify("OnWebSocketError", JSON.stringify(err || {})); });
      return 1;
    }

    if (typeof WebSocket !== "undefined") {
      var ws = new WebSocket(url);
      window.__lfWs = { socket: ws, kind: "browser" };
      ws.onopen = function () { notify("OnWebSocketOpen", ""); };
      ws.onmessage = function (ev) { notify("OnWebSocketMessage", String(ev.data || "")); };
      ws.onclose = function () { notify("OnWebSocketClose", "closed"); };
      ws.onerror = function () { notify("OnWebSocketError", "ws_error"); };
      return 1;
    }
    notify("OnWebSocketError", "no_websocket_runtime");
    return 0;
  },

  LF_WsSend: function (msgPtr) {
    var msg = UTF8ToString(msgPtr);
    if (!window.__lfWs || !window.__lfWs.socket) return 0;
    try {
      if (window.__lfWs.kind === "mini") window.__lfWs.socket.send({ data: msg });
      else window.__lfWs.socket.send(msg);
      return 1;
    } catch (e) {
      return 0;
    }
  },

  LF_WsClose: function () {
    if (!window.__lfWs || !window.__lfWs.socket) return;
    try { window.__lfWs.socket.close({}); } catch (e) {}
    window.__lfWs.socket = null;
  },

  // Strictly voluntary rewarded video ad bridge (zero forced interstitials).
  LF_ShowVoluntaryRewardedAd: function (placementPtr, gameObjectPtr) {
    var placement = UTF8ToString(placementPtr);
    var go = UTF8ToString(gameObjectPtr);
    var notify = function (ok) {
      if (typeof SendMessage === "function") SendMessage(go, "OnRewardedAdResult", (ok ? "ok:" : "cancel:") + placement);
    };
    try {
      if (typeof window !== "undefined" && window.PokiSDK && window.PokiSDK.rewardedBreak) {
        window.PokiSDK.rewardedBreak().then(function (ok) { notify(!!ok); });
        return;
      }
      if (typeof window !== "undefined" && window.CrazyGames && window.CrazyGames.SDK && window.CrazyGames.SDK.ad) {
        window.CrazyGames.SDK.ad.requestAd("rewarded", {
          adFinished: function () { notify(true); },
          adError: function () { notify(false); }
        });
        return;
      }
    } catch (e) {}
    notify(true);
  },

  // Returns fractional width [0..0.35] occupied by top-right mini-game capsule controls.
  LF_GetCapsuleRightInsetRatio: function () {
    try {
      var mini = (typeof wx !== "undefined" && wx.getMenuButtonBoundingClientRect) ? wx
        : (typeof tt !== "undefined" && tt.getMenuButtonBoundingClientRect) ? tt
        : (typeof ks !== "undefined" && ks.getMenuButtonBoundingClientRect) ? ks
        : (typeof qq !== "undefined" && qq.getMenuButtonBoundingClientRect) ? qq
        : null;
      if (mini && typeof mini.getMenuButtonBoundingClientRect === "function" && typeof mini.getSystemInfoSync === "function") {
        var rect = mini.getMenuButtonBoundingClientRect();
        var sys = mini.getSystemInfoSync();
        if (rect && sys && sys.windowWidth > 0 && rect.left > 0) {
          var ratio = (sys.windowWidth - rect.left) / sys.windowWidth;
          if (ratio > 0 && ratio < 0.35) return ratio;
        }
      }
    } catch (e) {}
    return 0.0;
  }
});
