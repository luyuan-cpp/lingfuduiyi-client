using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Lingfu.Network
{
    /// <summary>
    /// Unified WSS/HTTPS client:
    /// - Zero raw TCP sockets (strictly HTTPS + WSS/WS).
    /// - WebGL / Domestic & Overseas Minigames automatically route through LingfuPlatformBridge.jslib.
    /// - Native Desktop/Mobile/Console use thread-safe ClientWebSocket with serialized send lock & main-thread dispatch.
    /// </summary>
    public sealed class LingfuNetworkClient : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int LF_WsConnect(string url, string gameObjectName);
        [DllImport("__Internal")] private static extern int LF_WsSend(string msg);
        [DllImport("__Internal")] private static extern void LF_WsClose();
#endif

        public string lobbyBaseUrl = "http://127.0.0.1:19380";
        public string authToken;
        public bool IsConnected { get; private set; }

        public event Action OnSocketConnected;
        public event Action<string> OnSocketMessage;
        public event Action<string> OnSocketClosed;
        public event Action<string> OnSocketError;

        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;

        private void Update()
        {
            while (_mainThreadQueue.TryDequeue(out Action act))
            {
                try { act?.Invoke(); }
                catch (Exception ex) { Debug.LogError("[LingfuNetworkClient] Dispatch error: " + ex); }
            }
        }

        public void PostJson<TResp>(string path, object body, Action<TResp> onSuccess, Action<string> onError)
        {
            StartCoroutine(SendHttpCoroutine("POST", path, JsonUtility.ToJson(body), onSuccess, onError));
        }

        public void GetJson<TResp>(string path, Action<TResp> onSuccess, Action<string> onError)
        {
            StartCoroutine(SendHttpCoroutine("GET", path, null, onSuccess, onError));
        }

        private IEnumerator SendHttpCoroutine<TResp>(string method, string path, string jsonBody, Action<TResp> onSuccess, Action<string> onError)
        {
            string url = lobbyBaseUrl.TrimEnd('/') + path;
            using var req = new UnityWebRequest(url, method);
            req.downloadHandler = new DownloadHandlerBuffer();
            if (!string.IsNullOrEmpty(jsonBody))
            {
                byte[] raw = Encoding.UTF8.GetBytes(jsonBody);
                req.uploadHandler = new UploadHandlerRaw(raw);
                req.SetRequestHeader("Content-Type", "application/json");
            }
            if (!string.IsNullOrEmpty(authToken))
            {
                req.SetRequestHeader("Authorization", "Bearer " + authToken);
            }
            req.timeout = 10;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(string.IsNullOrEmpty(req.error) ? "http_error" : req.error);
                yield break;
            }
            try
            {
                TResp parsed = JsonUtility.FromJson<TResp>(req.downloadHandler.text);
                onSuccess?.Invoke(parsed);
            }
            catch (Exception ex)
            {
                onError?.Invoke("parse_error: " + ex.Message);
            }
        }

        public void ConnectWebSocket(string wsUrl)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            LF_WsConnect(wsUrl, gameObject.name);
#else
            CloseWebSocket();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            Task.Run(async () =>
            {
                try
                {
                    var sock = new ClientWebSocket();
                    _ws = sock;
                    await sock.ConnectAsync(new Uri(wsUrl), token);
                    _mainThreadQueue.Enqueue(() =>
                    {
                        IsConnected = true;
                        OnSocketConnected?.Invoke();
                    });
                    var buf = new byte[65536];
                    var sb = new StringBuilder();
                    while (!token.IsCancellationRequested && sock.State == WebSocketState.Open)
                    {
                        var res = await sock.ReceiveAsync(new ArraySegment<byte>(buf), token);
                        if (res.MessageType == WebSocketMessageType.Close) break;
                        sb.Append(Encoding.UTF8.GetString(buf, 0, res.Count));
                        if (res.EndOfMessage)
                        {
                            string msg = sb.ToString();
                            sb.Clear();
                            _mainThreadQueue.Enqueue(() => OnSocketMessage?.Invoke(msg));
                        }
                    }
                    _mainThreadQueue.Enqueue(() =>
                    {
                        IsConnected = false;
                        OnSocketClosed?.Invoke("closed");
                    });
                }
                catch (Exception ex)
                {
                    if (!token.IsCancellationRequested)
                    {
                        string err = ex.Message;
                        _mainThreadQueue.Enqueue(() =>
                        {
                            IsConnected = false;
                            OnSocketError?.Invoke(err);
                        });
                    }
                }
            }, token);
#endif
        }

        public void SendBattleAction(ClientActionDto act)
        {
            string json = JsonUtility.ToJson(act);
#if UNITY_WEBGL && !UNITY_EDITOR
            LF_WsSend(json);
#else
            var sock = _ws;
            if (sock == null || sock.State != WebSocketState.Open) return;
            byte[] data = Encoding.UTF8.GetBytes(json);
            Task.Run(async () =>
            {
                await _sendLock.WaitAsync();
                try
                {
                    if (sock.State == WebSocketState.Open)
                    {
                        await sock.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, CancellationToken.None);
                    }
                }
                catch (Exception ex)
                {
                    _mainThreadQueue.Enqueue(() => OnSocketError?.Invoke(ex.Message));
                }
                finally
                {
                    _sendLock.Release();
                }
            });
#endif
        }

        public void CloseWebSocket()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            LF_WsClose();
#else
            if (_cts != null) { _cts.Cancel(); _cts.Dispose(); _cts = null; }
            if (_ws != null) { try { _ws.Dispose(); } catch { } _ws = null; }
#endif
            IsConnected = false;
        }

        // WebGL SendMessage callbacks
        public void OnWebSocketOpen(string _) { IsConnected = true; OnSocketConnected?.Invoke(); }
        public void OnWebSocketMessage(string payload) { OnSocketMessage?.Invoke(payload); }
        public void OnWebSocketClose(string reason) { IsConnected = false; OnSocketClosed?.Invoke(reason); }
        public void OnWebSocketError(string err) { IsConnected = false; OnSocketError?.Invoke(err); }

        private void OnDestroy()
        {
            CloseWebSocket();
            _sendLock.Dispose();
        }
    }
}
