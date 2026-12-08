using System;
using System.Globalization;
using System.Linq;
using QuackAPI.API.Enums;
using QuackAPI.API.Features;
using UnityEngine;

namespace QuackTools.UI
{
    internal sealed class AdminMenu
    {
        private enum Tab { Players, Bans, Status }
        private enum PendingAction { None, Kick, Ban, Unban }

        private readonly int _windowId = "QuackTools.AdminMenu".GetHashCode();
        private Rect _window = new Rect(80, 80, 760, 510);
        private Vector2 _playersScroll;
        private Vector2 _detailsScroll;
        private Vector2 _banScroll;
        private bool _open;
        private bool _ownsCursor;
        private CursorLockMode _oldLock;
        private bool _oldVisible;
        private Tab _tab;
        private Player? _selected;
        private Player? _pendingPlayer;
        private PendingAction _pending;
        private ulong _pendingSteamId;
        private string _pendingReason = "";
        private TimeSpan? _pendingDuration;
        private string _search = "";
        private string _reason = "No reason specified.";
        private int _durationIndex;
        private string _container = "0";
        private string _item = "0";
        private string _message = "";
        private static readonly string[] Durations = { "Permanent", "1 hour", "1 day", "7 days" };

        internal void Toggle()
        {
            if (_open)
            {
                Close();
                return;
            }

            _oldLock = Cursor.lockState;
            _oldVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _ownsCursor = true;
            _open = true;
        }

        internal void Close()
        {
            _open = false;
            Cancel();
            if (_ownsCursor)
            {
                // Don't undo a cursor change another game screen made while we were open.
                if (Cursor.lockState == CursorLockMode.None && Cursor.visible)
                {
                    Cursor.lockState = _oldLock;
                    Cursor.visible = _oldVisible;
                }

                _ownsCursor = false;
            }
        }

        internal void Draw()
        {
            if (!_open)
            {
                return;
            }

            if (!Server.HasHostAuthority)
            {
                _selected = null;
                if (_pending != PendingAction.Unban || Server.State != SessionState.Offline)
                {
                    Cancel();
                }
            }

            _window.width = Mathf.Clamp(_window.width, 360, Mathf.Max(360, Screen.width - 20));
            _window.height = Mathf.Clamp(_window.height, 260, Mathf.Max(260, Screen.height - 20));
            _window.x = Mathf.Clamp(_window.x, 0, Mathf.Max(0, Screen.width - _window.width));
            _window.y = Mathf.Clamp(_window.y, 0, Mathf.Max(0, Screen.height - _window.height));
            _window = GUILayout.Window(_windowId, _window, DrawWindow, "QuackTools | Administration");
        }

        private void DrawWindow(int id)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Session: {Server.State} | Players: {Server.PlayerCount}");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close (F8)", GUILayout.Width(100)))
            {
                Close();
            }

            GUILayout.EndHorizontal();
            var next = (Tab)GUILayout.Toolbar((int)_tab, new[] { "Players", "Bans", "Status" });
            if (next != _tab)
            {
                _tab = next;
                Cancel();
                _message = "";
            }

            if (_tab == Tab.Players)
            {
                DrawPlayers();
            }
            else if (_tab == Tab.Bans)
            {
                DrawBans();
            }
            else
            {
                DrawStatus();
            }

            if (_pending != PendingAction.None)
            {
                DrawConfirmation();
            }

            if (!string.IsNullOrEmpty(_message))
            {
                GUILayout.Label(_message, GUI.skin.box);
            }

            GUI.DragWindow(new Rect(0, 0, 10000, 20));
        }

        private void DrawPlayers()
        {
            if (!Server.HasHostAuthority)
            {
                GUILayout.Label("Host a lobby to inspect and moderate its players.");
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(Mathf.Min(230, _window.width * 0.35f)));
            GUILayout.Label("Search players");
            _search = GUILayout.TextField(_search, 128);
            _playersScroll = GUILayout.BeginScrollView(_playersScroll);
            foreach (var player in Player.List)
            {
                if (!player.IsConnected || (!string.IsNullOrWhiteSpace(_search) &&
                    Label(player).IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0))
                {
                    continue;
                }

                if (GUILayout.Button((ReferenceEquals(_selected, player) ? "> " : "") + Label(player)))
                {
                    if (!ReferenceEquals(_selected, player))
                    {
                        _selected = player;
                        Cancel();
                        _message = "";
                    }
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.BeginVertical();
            _detailsScroll = GUILayout.BeginScrollView(_detailsScroll);
            if (_selected == null || !_selected.IsConnected)
            {
                _selected = null;
                Cancel();
                GUILayout.Label("Select a connected player.");
            }
            else
            {
                DrawDetails(_selected);
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void DrawDetails(Player player)
        {
            GUILayout.Label(Label(player), GUI.skin.box);
            GUILayout.Label($"Steam ID: {player.SteamId?.ToString() ?? "Unavailable"}");
            GUILayout.Label($"Identity ready: {player.IdentityReady} | Connected: {player.ConnectedDuration:hh\\:mm\\:ss}");
            GUILayout.Label($"Role: {(player.IsHost ? "Host (protected)" : "Client")}");
            GUILayout.Label($"Avatar: {Read(() => player.HasAvatar ? "Present" : "Unavailable")}");
            GUILayout.Label($"Health: {Read(() => $"{Format(player.Health)} / {Format(player.MaxHealth)}")}");
            GUILayout.Label($"Alive: {Read(() => player.IsAlive?.ToString() ?? "Unavailable")}");
            GUILayout.Label($"Position: {Read(() => player.Position?.ToString("F2") ?? "Unavailable")}");
            GUILayout.Label($"Rotation: {Read(() => player.Rotation?.eulerAngles.ToString("F1") ?? "Unavailable")}");

            GUILayout.Space(8);
            GUILayout.Label("Inventory (game-defined IDs)");
            GUILayout.Label($"Module: {Read(() => player.Inventory.IsAvailable ? "Available" : "Unavailable")}");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Container");
            _container = GUILayout.TextField(_container, 10, GUILayout.Width(65));
            GUILayout.Label("Item");
            _item = GUILayout.TextField(_item, 10, GUILayout.Width(65));
            GUILayout.EndHorizontal();
            if (int.TryParse(_container, out int container) && container >= 0)
            {
                GUILayout.Label($"Container size: {Read(() => player.Inventory.GetContainerSize(container)?.ToString() ?? "Unavailable")}");
                if (int.TryParse(_item, out int item) && item >= 0)
                {
                    GUILayout.Label($"Item count: {Read(() => player.Inventory.Count(container, item)?.ToString() ?? "Unavailable")}");
                }
            }

            GUILayout.Space(8);
            GUILayout.Label("Moderation reason");
            _reason = GUILayout.TextField(_reason, 256);
            bool previous = GUI.enabled;
            try
            {
                // Never assume the selected player is still connected. Client IDs are reusable, ducks are not.
                GUI.enabled = previous && Server.HasHostAuthority && player.IsConnected && !player.IsHost;
                if (GUILayout.Button("Kick player"))
                {
                    Begin(PendingAction.Kick, player, null);
                }

                GUI.enabled = GUI.enabled && BanManager.Enabled && player.IdentityReady && player.SteamId.HasValue;
                _durationIndex = GUILayout.SelectionGrid(_durationIndex, Durations, 2);
                if (GUILayout.Button("Ban player"))
                {
                    TimeSpan? duration = _durationIndex == 0 ? (TimeSpan?)null : TimeSpan.FromHours(_durationIndex == 1 ? 1 : _durationIndex == 2 ? 24 : 168);
                    Begin(PendingAction.Ban, player, duration);
                }
            }
            finally
            {
                GUI.enabled = previous;
            }

            if (!BanManager.Enabled)
            {
                GUILayout.Label("Persistent bans disabled in QuackAPI preferences.");
            }
        }

        private void DrawBans()
        {
            if (!Server.HasHostAuthority && Server.State != SessionState.Offline)
            {
                GUILayout.Label("Local ban management is unavailable in another host's lobby.");
                return;
            }

            GUILayout.Label($"Local ban storage: {(BanManager.StorageReady ? "Ready" : "Unavailable")} | Enforcement: {(BanManager.Enabled ? "Enabled" : "Disabled")}");
            _banScroll = GUILayout.BeginScrollView(_banScroll);
            foreach (var ban in BanManager.Records.OrderByDescending(record => record.CreatedAtUtc))
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"Steam ID: {ban.SteamId} | {(ban.IsExpired ? "Expired" : "Active")}");
                GUILayout.Label($"Reason: {ban.Reason}");
                GUILayout.Label($"Expires: {(ban.ExpiresAtUtc?.ToLocalTime().ToString("g") ?? "Never")}");
                if (GUILayout.Button("Remove ban"))
                {
                    Cancel();
                    _pending = PendingAction.Unban;
                    _pendingSteamId = ban.SteamId;
                }

                GUILayout.EndVertical();
            }

            GUILayout.EndScrollView();
        }

        private void DrawStatus()
        {
            GUILayout.Label($"Network state: {Server.State}");
            GUILayout.Label($"Host authority: {Server.HasHostAuthority}");
            GUILayout.Label($"Local host: {(Server.LocalHost == null ? "Unavailable" : Label(Server.LocalHost))}");
            GUILayout.Label($"Tracked connections: {Server.PlayerCount}");
            GUILayout.Label($"Ban storage: {BanManager.StorageReady}");
            GUILayout.Label($"Ban enforcement: {BanManager.Enabled}");
            GUILayout.Label("Player health, avatar and inventory values are read-only.");
            GUILayout.Label("F8 toggles this panel. Game controls may remain active.");
            GUILayout.Label("No moderation actions are sent from client-only sessions.");
        }

        private void Begin(PendingAction action, Player player, TimeSpan? duration)
        {
            Cancel();
            _pending = action;
            _pendingPlayer = player;
            _pendingSteamId = player.SteamId ?? 0;
            _pendingReason = _reason;
            _pendingDuration = duration;
        }

        private void DrawConfirmation()
        {
            if (_pending != PendingAction.Unban &&
                (_pendingPlayer == null || !_pendingPlayer.IsConnected || _pendingPlayer.IsHost || !Server.HasHostAuthority))
            {
                Cancel();
                _message = "Action cancelled: player or host authority changed.";
                return;
            }

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(_pending == PendingAction.Unban ? $"Remove ban for Steam ID {_pendingSteamId}?" :
                $"{_pending} {Label(_pendingPlayer!)}? Reason: {_pendingReason}" +
                (_pending == PendingAction.Ban ? $" | Duration: {_pendingDuration?.ToString() ?? "Permanent"}" : ""));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Confirm"))
            {
                try
                {
                    switch (_pending)
                    {
                        case PendingAction.Kick:
                            _message = $"Kick: {Moderation.Kick(_pendingPlayer, _pendingReason)}";
                            break;
                        case PendingAction.Ban:
                            _message = _pendingPlayer!.SteamId == _pendingSteamId
                                ? $"Ban: {BanManager.Ban(_pendingPlayer, _pendingReason, _pendingDuration)}"
                                : "Ban cancelled: Steam identity changed.";
                            break;
                        case PendingAction.Unban:
                            _message = $"Unban: {BanManager.Unban(_pendingSteamId)}";
                            break;
                    }
                }
                catch (Exception exception)
                {
                    _message = $"Action failed: {exception.GetType().Name}";
                }
                finally
                {
                    Cancel();
                }
            }

            if (GUILayout.Button("Cancel"))
            {
                Cancel();
            }

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void Cancel()
        {
            _pending = PendingAction.None;
            _pendingPlayer = null;
            _pendingSteamId = 0;
            _pendingReason = "";
            _pendingDuration = null;
        }

        private static string Label(Player player)
        {
            string name = string.IsNullOrWhiteSpace(player.DisplayName) ? "Unknown player" : player.DisplayName!;
            return $"{name} (ID {player.Id})";
        }

        private static string Format(float? value)
        {
            return value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "Unavailable";
        }

        private static string Read(Func<string> query)
        {
            try
            {
                return query();
            }
            catch (Exception exception)
            {
                return $"Unavailable ({exception.GetType().Name})";
            }
        }
    }
}
