using System;
using System.Collections.Generic;
using UnityEngine;

namespace SRCoop
{
    // IMGUI windows: F10 — co-op panel (host/join/roster), T — chat overlay.

    public class CoopUi : MonoBehaviour
    {
        CoopCore Core { get { return CoopCore.Instance; } }

        bool showWindow = true;
        Rect winRect = new Rect(24f, 60f, 400f, 0f);
        int selectedMode; // 0 = TCP, 1 = Steam

        string hostPortText = "16501";
        string joinAddressText = "";
        string joinPortText = "16501";
        string lobbyCodeText = "";
        string chatInput = "";

        readonly List<string> chatLog = new List<string>();
        readonly List<string> toastTexts = new List<string>();
        readonly List<float> toastTimes = new List<float>();

        GUIStyle smallStyle;
        GUIStyle logStyle;
        GUIStyle headerStyle;
        bool stylesReady;

        bool chatOpen;
        Rect chatRect = new Rect(24f, 0f, 340f, 240f);
        bool chatWantFocus;
        Vector2 chatScroll;

        void Start()
        {
            hostPortText = Settings.Port.Value.ToString();
            joinPortText = Settings.Port.Value.ToString();
            if (Core != null)
            {
                Core.OnChat += OnChatMessage;
                Core.OnStatus += OnCoreStatus;
            }
        }

        void OnChatMessage(string name, string text)
        {
            lock (chatLog)
            {
                chatLog.Add("<b>" + name + ":</b> " + text);
                while (chatLog.Count > 80) chatLog.RemoveAt(0);
            }
            ShowToast(name + ": " + text);
        }

        void OnCoreStatus(string message)
        {
            ShowToast(message);
        }

        void ShowToast(string text)
        {
            lock (toastTexts)
            {
                toastTexts.Add(text);
                toastTimes.Add(Time.time);
                while (toastTexts.Count > 4)
                {
                    toastTexts.RemoveAt(0);
                    toastTimes.RemoveAt(0);
                }
            }
        }

        void Update()
        {
            if (Input.GetKeyDown(Settings.UiKey.Value))
            {
                showWindow = !showWindow;
                // First invocation: put the chat window below the panel.
                if (showWindow && chatRect.y <= 0f) chatRect.y = Screen.height - 260f;
            }
            if (Input.GetKeyDown(KeyCode.T))
            {
                chatOpen = !chatOpen;
                if (chatOpen && chatRect.y <= 0f) chatRect.y = Screen.height - 260f;
                if (chatOpen) chatWantFocus = true;
            }
            if (chatOpen && Input.GetKeyDown(KeyCode.Escape) && chatInput.Length == 0)
            {
                chatOpen = false;
            }
            if (chatOpen && Input.GetKeyDown(KeyCode.Return) && chatInput.Trim().Length > 0 && Core != null)
            {
                Core.SendChat(chatInput);
                chatInput = "";
                chatWantFocus = true;
            }
        }

        void InitStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            try
            {
                smallStyle = new GUIStyle(GUI.skin.label);
                smallStyle.fontSize = 12;
                smallStyle.wordWrap = true;

                headerStyle = new GUIStyle(GUI.skin.label);
                headerStyle.fontSize = 13;
                headerStyle.fontStyle = FontStyle.Bold;

                logStyle = new GUIStyle(GUI.skin.label);
                logStyle.fontSize = 12;
                logStyle.wordWrap = true;
                logStyle.richText = true;
            }
            catch
            {
                smallStyle = null;
                logStyle = null;
                headerStyle = null;
            }
        }

        void OnGUI()
        {
            InitStyles();
            DrawToasts();
            if (showWindow) DrawWindow();
            if (chatOpen) DrawChat();
        }

        void DrawToasts()
        {
            lock (toastTexts)
            {
                float y = 8f;
                for (int i = 0; i < toastTexts.Count; i++)
                {
                    float age = Time.time - toastTimes[i];
                    if (age > 6f) continue;
                    GUI.Label(new Rect(12f, y, 420f, 22f), toastTexts[i], smallStyle != null ? smallStyle : GUI.skin.label);
                    y += 20f;
                }
            }
        }

        void DrawWindow()
        {
            float top = Mathf.Min(winRect.y, Screen.height - 40f);
            if (top < 8f) top = 8f;
            winRect = GUILayout.Window(77110, new Rect(winRect.x, top, winRect.width, 10f), WindowBody, "Slime Rancher Co-op 0.1");
        }

        void WindowBody(int id)
        {
            var core = Core;
            if (core == null) return;

            GUILayout.Label("Статус: " + StateLabel(core.State), smallStyle);

            if (core.State == SessionState.Idle)
            {
                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(selectedMode == 0 ? "[Локальная сеть]" : " Локальная сеть ")) selectedMode = 0;
                if (GUILayout.Button(selectedMode == 1 ? "[Steam]" : " Steam ")) selectedMode = 1;
                GUILayout.EndHorizontal();
                GUILayout.Space(6);

                if (selectedMode == 0)
                {
                    GUILayout.Label("Сервер:", headerStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Порт:", smallStyle, GUILayout.Width(40f));
                    hostPortText = GUILayout.TextField(hostPortText, 6, GUILayout.Width(80f));
                    if (GUILayout.Button("Создать сервер"))
                    {
                        int port;
                        if (int.TryParse(hostPortText, out port) && port > 0 && port < 65536)
                        {
                            Settings.Port.Value = port;
                            core.StartHostTcp(port);
                        }
                        else ShowToast("Неверный порт.");
                    }
                    GUILayout.EndHorizontal();

                    GUILayout.Space(6);
                    GUILayout.Label("Подключение:", headerStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("IP:", smallStyle, GUILayout.Width(24f));
                    joinAddressText = GUILayout.TextField(joinAddressText);
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Порт:", smallStyle, GUILayout.Width(40f));
                    joinPortText = GUILayout.TextField(joinPortText, 6, GUILayout.Width(80f));
                    if (GUILayout.Button("Подключиться"))
                    {
                        int port;
                        if (int.TryParse(joinPortText, out port) && port > 0 && port < 65536 && joinAddressText.Trim().Length > 0)
                        {
                            Settings.Port.Value = port;
                            core.StartJoinTcp(joinAddressText.Trim(), port);
                        }
                        else ShowToast("Неверный IP или порт.");
                    }
                    GUILayout.EndHorizontal();
                }
                else
                {
                    bool steamOk = core.SteamAvailable();
                    if (!steamOk)
                    {
                        GUILayout.Label("Steam недоступен: запустите игру из Steam. Работает режим локальной сети.", smallStyle);
                    }
                    else
                    {
                        GUILayout.Label("Сервер:", headerStyle);
                        if (GUILayout.Button("Создать Steam-комнату"))
                        {
                            core.StartHostSteam(Mathf.Clamp(Settings.SteamLobbyType.Value, 0, 2));
                        }
                        GUILayout.Space(6);
                        GUILayout.Label("Подключение:", headerStyle);
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("Код:", smallStyle, GUILayout.Width(40f));
                        lobbyCodeText = GUILayout.TextField(lobbyCodeText);
                        GUILayout.EndHorizontal();
                        if (GUILayout.Button("Подключиться"))
                        {
                            if (lobbyCodeText.Trim().Length > 0) core.StartJoinSteam(lobbyCodeText.Trim());
                            else ShowToast("Введите код комнаты от хоста.");
                        }
                    }
                }
            }
            else
            {
                if (core.State == SessionState.Hosting)
                {
                    string info = transportInfo(core);
                    if (info.Length > 0)
                    {
                        GUILayout.Label("Код для друзей:", smallStyle);
                        GUILayout.Label(info, logStyle);
                        if (GUILayout.Button("Копировать в буфер"))
                        {
                            GUIUtility.systemCopyBuffer = info;
                            ShowToast("Скопировано.");
                        }
                    }
                    else
                    {
                        GUILayout.Label("Создаём комнату...", smallStyle);
                    }
                }

                GUILayout.Space(6);
                GUILayout.Label("Игроки в комнате:", headerStyle);
                foreach (var kv in core.players)
                {
                    string mark = kv.Value.Id == core.MyId ? " (вы)" : "";
                    GUILayout.Label("• " + kv.Value.Name + mark, smallStyle);
                }
                GUILayout.Space(6);
                if (GUILayout.Button("Отключиться"))
                {
                    core.Disconnect();
                }
            }

            GUILayout.Space(8);
            GUILayout.Label("F10 — окно, T — чат. Мир (слаймы, плоты) пока не синхронизируется: каждый видит свою ферму.", smallStyle);

            GUI.DragWindow(new Rect(0, 0, 10000, 26));
        }

        string transportInfo(CoopCore core)
        {
            return core.HostCode != null ? core.HostCode : "";
        }

        string StateLabel(SessionState s)
        {
            switch (s)
            {
                case SessionState.Idle: return "не подключен";
                case SessionState.Hosting: return "сервер";
                case SessionState.Connecting: return "подключение...";
                case SessionState.Connected: return "подключено";
            }
            return "?";
        }

        void DrawChat()
        {
            var core = Core;
            float top = chatRect.y <= 0f ? Screen.height - 260f : chatRect.y;
            float h = 240f;
            chatRect = GUILayout.Window(77111, new Rect(chatRect.x, top, chatRect.width, h), ChatBody, "Чат (Enter — отправить, Esc — закрыть)");
        }

        void ChatBody(int id)
        {
            lock (chatLog)
            {
                chatScroll = GUILayout.BeginScrollView(chatScroll, GUILayout.Height(170f));
                for (int i = 0; i < chatLog.Count; i++)
                {
                    GUILayout.Label(chatLog[i], logStyle != null ? logStyle : GUI.skin.label);
                }
                GUILayout.EndScrollView();
            }

            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("srcoopChatInput");
            chatInput = GUILayout.TextField(chatInput, MaxPacket.ChatLen);
            if (chatWantFocus)
            {
                GUIUtility.FocusControl("srcoopChatInput");
                chatWantFocus = false;
            }
            if (GUILayout.Button(">>", GUILayout.Width(44f)))
            {
                if (chatInput.Trim().Length > 0 && Core != null)
                {
                    Core.SendChat(chatInput);
                    chatInput = "";
                    chatWantFocus = true;
                }
            }
            GUILayout.EndHorizontal();
        }
    }
}
