using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx;
using HarmonyLib;
using ModdingToolkit;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlayableAreaExpansion
{
    // Moves Wobbly Life's play-area border far out, per world: a higher ceiling and walls out over the open sea.
    // Off in every world until switched on in pause > Mods > This world. A bigger area applies at once; a smaller one
    // the next time the island loads, so nobody is left outside a wall that moved in.
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("cwan.moddingtoolkit", "0.4.0")]
    [TestedGameVersions("1.0.0.3", "1.1.0.0", "1.2.0.0")]
    public class Plugin : ToolkitMod
    {
        internal static ManualLogSource L;

        // Vanilla: the ceiling's underside is at y 495 and the walls' inner faces at ±1495.
        internal const float VanillaCeiling = 495f, VanillaWalls = 1495f;
        private const int MaxCeiling = 5000, MaxWalls = 12000;
        private const float VanillaCrusherRange = 2000f, ExpandedCrusherRange = 12500f;

        // Steps, not sliders: the game's slider runs while the stick is held sideways, so a drifting thumb moves it far.
        private static readonly int[] CeilingSteps = { 1000, 1500, 2000, 3000, 5000 };
        private static readonly int[] WallSteps = { 2000, 3000, 4000, 6000, 12000 };

        private WorldConfigFile _world;
        private WorldSetting<bool> _raise, _push;
        private WorldSetting<int> _height, _distance;
        private bool _patched;
        private Scene _island;
        private ModChannel _channel;
        private readonly HashSet<uint> _channelPeers = new HashSet<uint>();
        private float _crusherRange = VanillaCrusherRange;
        private float _syncedCeiling, _syncedWalls;
        private bool _hasSyncedBorder;

        private void Awake()
        {
            L = Log;
            _world = WorldConfig.For(this);
            _raise = _world.Bind("Ceiling", "Raise", false, "Raise the ceiling in this world.");
            _height = _world.Bind("Ceiling", "Height", 1500, "Height of the ceiling in metres (world y of its underside). Vanilla: 495.",
                new AcceptableValueRange<int>((int)VanillaCeiling, MaxCeiling));
            _push = _world.Bind("Walls", "PushOut", false, "Push the four walls out in this world.");
            _distance = _world.Bind("Walls", "Distance", 3000, "Distance of the walls from the island's centre in metres. Vanilla: 1495. Past the island's edge (1500) the mod also adds a seabed, gives the ships out there colliders, and stops vehicles freezing or vanishing.",
                new AcceptableValueRange<int>((int)VanillaWalls, MaxWalls));
            // Apply asks first, so a stray press on a controller doesn't change the area.
            _world.ConfirmChanges("Change this world's play area? A bigger area applies now; a smaller one the next time the world loads.");

            // Values arrive when the world loads (shortly after the island scene), when someone applies a change, and
            // on a client when the host sends its values.
            _world.WorldChanged += Refresh;
            _raise.Changed += _ => Refresh();
            _push.Changed += _ => Refresh();
            _height.Changed += _ => Refresh();
            _distance.Changed += _ => Refresh();

            _channel = Net.Channel(this, "border");
            if (_channel != null)
            {
                _channel.Received += OnBorderMessage;
                _channel.PeerJoined += peer =>
                {
                    if (peer != null) _channelPeers.Add(peer.ConnectionId);
                    if (Net.IsAuthority) SyncHostBorder();
                };
            }
            Net.PeerReady += _ => { if (Net.IsAuthority) SyncHostBorder(); };
            Net.PeerLeft += peer =>
            {
                if (peer != null) _channelPeers.Remove(peer.ConnectionId);
                if (Net.IsAuthority) SyncHostBorder();
            };
            GameInstance.onAssignedPlayerCharacter += _ => { if (Net.IsAuthority) SyncHostBorder(); };
            Net.SessionChanged += () =>
            {
                _channelPeers.Clear();
                _hasSyncedBorder = false;
                SetCrusherRange(VanillaCrusherRange);
            };

            // Pause > Mods > This world, for player 1 on the host.
            ModSettings.AddWorldPage(this, MyPluginInfo.PLUGIN_NAME, page =>
            {
                page.Note("A bigger area applies at once. A smaller one applies the next time this world loads.");
                page.Toggle("Raise the ceiling", _raise);
                page.Choice("Ceiling height", _height, CeilingSteps, Metres);
                page.Toggle("Push the walls out", _push);
                page.Choice("Wall distance from the centre", _distance, WallSteps, Metres);
                page.Note("Vanilla: ceiling 495 m, walls 1495 m. Planes still explode if they hit the border hard.");
            });
        }

        private static string Metres(int v) => v.ToString("N0", CultureInfo.InvariantCulture) + " m";

        protected override void OnModLoaded()
        {
            // The toolkit applies the patches all or nothing. Moved walls without both would freeze or despawn vehicles
            // past the old edge, so after a game update that breaks one, do nothing.
            _patched = PatchesActive;
            if (!_patched) L.LogError("This game version changed code the mod needs; the border stays vanilla.");
        }

        protected override void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                // A new world (island, space, arcade, menu) starts from vanilla; only the island is changed.
                if (mode == LoadSceneMode.Single)
                {
                    _island = default;
                    Border.Reset();
                    PastTheGrid.Reset();
                    if (Net.IsAuthority) SetCrusherRange(VanillaCrusherRange);
                }
                if (!_patched) return;

                if (scene.name == "WobblyIsland")
                {
                    _island = scene;
                    Border.Prepare(scene);
                    L.LogInfo(_world.IsLoaded ? "Island loaded; this world's settings are here." : "Island loaded; waiting for this world's settings.");
                    Refresh();
                }
                else if (scene.name == "WobblyIsland_Docks" && PastTheGrid.Active) PastTheGrid.FitShips(scene);
            }
            catch (Exception e)
            {
                L.LogError($"Could not apply to scene '{scene.name}': {e}");
            }
        }

        // Grows the border to this world's settings. Anything smaller than the current border waits for the next load.
        private void Refresh()
        {
            try
            {
                if (!_patched || !_island.IsValid() || !_island.isLoaded) return;
                if (!Net.IsAuthority && _hasSyncedBorder)
                    Border.Grow(_island, _syncedCeiling, _syncedWalls);
                if (!_world.IsLoaded) return;
                float ceiling = _raise.Value ? Mathf.Clamp(_height.Value, VanillaCeiling, MaxCeiling) : VanillaCeiling;
                float walls = _push.Value ? Mathf.Clamp(_distance.Value, VanillaWalls, MaxWalls) : VanillaWalls;
                Border.Grow(_island, ceiling, walls);
                if (ceiling < Border.Ceiling - 0.5f || walls < Border.WallDistance - 0.5f)
                    L.LogInfo($"This world's settings want a smaller area (ceiling {ceiling:F0}, walls {walls:F0}); that applies the next time the island loads.");
                if (Net.IsAuthority) SyncHostBorder();
            }
            catch (Exception e)
            {
                L.LogError("Could not apply this world's settings: " + e);
            }
        }

        private void SyncHostBorder()
        {
            if (!_patched || !Net.IsAuthority || !_island.IsValid() || !_island.isLoaded) return;
            bool needWide = Border.WallDistance > VanillaCrusherRange || Border.Ceiling > VanillaCrusherRange;
            var remotePlayers = Net.Players.Where(p => !p.IsLocal).ToList();
            bool allReady = remotePlayers.Count > 0 && remotePlayers.All(p => _channelPeers.Contains(p.ConnectionId));
            SetCrusherRange(needWide && allReady ? ExpandedCrusherRange : VanillaCrusherRange);
            if (_channel == null || _channelPeers.Count == 0) return;
            using (var ms = new MemoryStream(13))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write((byte)1);
                bw.Write(Border.Ceiling);
                bw.Write(Border.WallDistance);
                bw.Write(_crusherRange);
                _channel.SendToClients(ms.ToArray());
            }
        }

        private void OnBorderMessage(ModPeer from, byte[] data)
        {
            if (!_patched || Net.IsAuthority || from == null || !from.IsHost || data == null || data.Length < 13) return;
            try
            {
                using (var br = new BinaryReader(new MemoryStream(data)))
                {
                    if (br.ReadByte() != 1) return;
                    _syncedCeiling = Mathf.Clamp(br.ReadSingle(), VanillaCeiling, MaxCeiling);
                    _syncedWalls = Mathf.Clamp(br.ReadSingle(), VanillaWalls, MaxWalls);
                    float crusher = Mathf.Clamp(br.ReadSingle(), VanillaCrusherRange, ExpandedCrusherRange);
                    _hasSyncedBorder = true;
                    SetCrusherRange(crusher);
                    if (_island.IsValid() && _island.isLoaded)
                        Border.Grow(_island, _syncedCeiling, _syncedWalls);
                }
            }
            catch (Exception e) { L.LogError("Applying host's live border failed: " + e); }
        }

        private void SetCrusherRange(float range)
        {
            if (Mathf.Approximately(_crusherRange, range)) return;
            try
            {
                var nc = AccessTools.TypeByName("NetworkCrusher");
                if (nc == null) return;
                foreach (var name in new[] { "xPosCrusher", "yPosCrusher", "zPosCrusher" })
                {
                    var f = nc.GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                    var crusher = f?.GetValue(null);
                    if (crusher == null) continue;
                    var setRange = crusher.GetType().GetMethod("SetRange", new[] { typeof(float), typeof(float) });
                    if (setRange != null) setRange.Invoke(crusher, new object[] { -range, range });
                    else
                    {
                        crusher.GetType().GetProperty("Min")?.SetValue(crusher, -range);
                        crusher.GetType().GetProperty("Max")?.SetValue(crusher, range);
                    }
                }
                _crusherRange = range;
                L.LogInfo($"Network position crusher range set to ±{range:F0} m.");
            }
            catch (Exception e) { L.LogError("Updating NetworkCrusher range failed: " + e); }
        }
    }
}
