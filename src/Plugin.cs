using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace SRCoop
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "ru.alice.srcoop";
        public const string PluginName = "Slime Rancher Co-op";
        public const string PluginVersion = "0.1.0";

        void Awake()
        {
            SRCoopLog.log = Logger;
            Settings.Init(Config);

            var go = new GameObject("SRCoopRoot");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<CoopCore>();
            go.AddComponent<CoopUi>();

            SRCoopLog.Info("SRCoop " + PluginVersion + " загружен. F10 — окно кооператива, T — чат.");
        }
    }

    public static class SRCoopLog
    {
        internal static ManualLogSource log;

        public static void Info(string s)
        {
            if (log != null) log.LogInfo("[SRCoop] " + s);
            else Debug.Log("[SRCoop] " + s);
        }

        public static void Warn(string s)
        {
            if (log != null) log.LogWarning("[SRCoop] " + s);
            else Debug.LogWarning("[SRCoop] " + s);
        }
    }

    public static class Settings
    {
        public static ConfigEntry<int> Port;
        public static ConfigEntry<int> MaxPlayers;
        public static ConfigEntry<float> UpdateRate;
        public static ConfigEntry<int> SteamLobbyType;
        public static ConfigEntry<KeyCode> UiKey;
        public static ConfigEntry<string> PlayerName;
        public static ConfigEntry<bool> UseSteam;

        public static void Init(ConfigFile config)
        {
            Port = config.Bind<int>("General", "Port", 16501, "TCP-порт для игры по локальной сети или VPN (Radmin, Hamachi).");
            MaxPlayers = config.Bind<int>("General", "MaxPlayers", 4, "Максимум игроков в комнате (2-8).");
            UpdateRate = config.Bind<float>("General", "UpdateRate", 10f, "Отправок позиции в секунду.");
            SteamLobbyType = config.Bind<int>("General", "SteamLobbyType", 2, "Тип Steam-комнаты: 0 приватная, 1 для друзей, 2 публичная (подключение по коду).");
            UiKey = config.Bind<KeyCode>("General", "UiKey", KeyCode.F10, "Клавиша открытия окна кооператива.");
            PlayerName = config.Bind<string>("General", "PlayerName", "", "Имя игрока. Пусто — используется имя из Steam.");
            UseSteam = config.Bind<bool>("General", "UseSteam", true, "Разрешить Steam-транспорт (через Steamworks игры).");
        }
    }
}
