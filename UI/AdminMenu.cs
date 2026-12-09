using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using QuackAPI.API.Enums;
using QuackAPI.API.Features;
using UnityEngine;

namespace QuackTools.UI
{
    internal sealed class AdminMenu
    {
        private enum Tab { Players, Bans, World, Items, Activity, Status }
        private enum PendingAction { None, Kick, Ban, Unban }

        private readonly int _windowId = "QuackTools.AdminMenu".GetHashCode();
        private Rect _window = new Rect(80, 80, 760, 510);
        private Vector2 _playersScroll;
        private Vector2 _detailsScroll;
        private Vector2 _banScroll;
        private Vector2 _worldScroll;
        private Vector2 _activityScroll;
        private Vector2 _itemsScroll;
        private readonly Dictionary<int, Item> _definitions = new Dictionary<int, Item>();
        private IReadOnlyList<Item> _catalog = Array.Empty<Item>();
        private Item? _selectedItem;
        private string _itemSearch = "";
        private int _itemPage;
        private bool _catalogCaptured;
        private IReadOnlyList<WorldObject> _world = Array.Empty<WorldObject>();
        private IReadOnlyList<ActivityRecord> _activity = Array.Empty<ActivityRecord>();
        private IReadOnlyList<InventorySlot>? _slots;
        private Player? _slotPlayer;
        private int _slotContainer;
        private string _worldSearch = "";
        private string _activityKind = "";
        private string _activityClient = "";
        private IReadOnlyList<int>? _containerIds;
        private Player? _containerPlayer;
        private int _worldPage;
        private WorldObject? _worldSelected;
        private bool _worldCaptured;
        private const int WorldPageSize = 30;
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
            ClearWorld();
            ClearCatalog();
            _slots = null;
            _slotPlayer = null;
            _containerIds = null;
            _containerPlayer = null;
            _activity = Array.Empty<ActivityRecord>();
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
                ClearWorld();
                if (Server.State != SessionState.Offline)
                {
                    ClearCatalog();
                }
                _slots = null;
                _slotPlayer = null;
                _containerIds = null;
                _containerPlayer = null;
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
            // An opaque content panel. We are inspecting ducks, not looking through the menu at them.
            var originalColor = GUI.color;
            try
            {
                GUI.color = new Color(0.10f, 0.12f, 0.15f, 1f);
                GUI.DrawTexture(new Rect(2f, 20f, _window.width - 4f, _window.height - 22f), Texture2D.whiteTexture);
            }
            finally
            {
                GUI.color = originalColor;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Session: {Server.State} | Players: {Server.PlayerCount}");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close (F8)", GUILayout.Width(100)))
            {
                Close();
            }

            GUILayout.EndHorizontal();
            var next = (Tab)GUILayout.Toolbar((int)_tab, new[] { "Players", "Bans", "World", "Items", "Activity", "Status" });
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
            else if (_tab == Tab.World)
            {
                DrawWorld();
            }
            else if (_tab == Tab.Items)
            {
                DrawItems();
            }
            else if (_tab == Tab.Activity)
            {
                DrawActivity();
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
                        _slots = null;
                        _slotPlayer = null;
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
            if (!ReferenceEquals(_containerPlayer, player))
            {
                _containerIds = null;
                _containerPlayer = player;
            }

            if (GUILayout.Button("Discover configured containers"))
            {
                _containerIds = null;
                _message = Read(() =>
                {
                    _containerIds = player.Inventory.GetContainerIds();
                    return _containerIds == null ? "Inventory setup unavailable." : $"Found {_containerIds.Count} configured container IDs.";
                });
            }

            if (_containerIds != null)
            {
                GUILayout.Label("Choose a configured container:");
                foreach (var id in _containerIds)
                {
                    if (GUILayout.Button($"Container {id}"))
                    {
                        _container = id.ToString(CultureInfo.InvariantCulture);
                        _slots = null;
                    }
                }
            }

            GUILayout.Label($"Module: {Read(() => player.Inventory.IsAvailable ? "Available" : "Unavailable")}");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Container");
            _container = GUILayout.TextField(_container, 11, GUILayout.Width(105));
            GUILayout.Label("Item");
            _item = GUILayout.TextField(_item, 11, GUILayout.Width(105));
            GUILayout.EndHorizontal();
            if (int.TryParse(_container, out int container))
            {
                GUILayout.Label($"Container size: {Read(() => player.Inventory.GetContainerSize(container)?.ToString() ?? "Unavailable")}");
                if (int.TryParse(_item, out int item))
                {
                    GUILayout.Label($"Item count: {Read(() => player.Inventory.Count(container, item)?.ToString() ?? "Unavailable")}");
                }

                if (GUILayout.Button("Capture inventory slots"))
                {
                    _slots = null;
                    _slotPlayer = player;
                    _slotContainer = container;
                    _message = Read(() =>
                    {
                        _slots = player.Inventory.GetSlots(container);
                        if (_slots != null)
                        {
                            foreach (var id in _slots.Where(slot => slot.ItemId.HasValue).Select(slot => slot.ItemId!.Value).Distinct())
                            {
                                ResolveDefinition(id);
                            }
                        }

                        return _slots == null ? "Container unavailable." : $"Captured {_slots.Count} slots.";
                    });
                }

                if (_slots != null && ReferenceEquals(_slotPlayer, player) && _slotContainer == container)
                {
                    GUILayout.Label("Captured slots (refresh after changes)");
                    foreach (var slot in _slots.Take(64))
                    {
                        GUILayout.Label(slot.IsEmpty ? $"Slot {slot.Index}: Empty" : $"Slot {slot.Index}: {ItemLabel(slot.ItemId)} x{slot.Amount}");
                    }

                    if (_slots.Count > 64)
                    {
                        GUILayout.Label("Only the first 64 slots are displayed.");
                    }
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

        private void ClearWorld()
        {
            _world = Array.Empty<WorldObject>();
            _worldSelected = null;
            _worldPage = 0;
            _worldCaptured = false;
        }

        private void DrawWorld()
        {
            if (!World.IsAvailable)
            {
                GUILayout.Label("Host a lobby to inspect its network objects.");
                return;
            }

            GUILayout.Label($"Active scene: {Read(() => World.ActiveScene ?? "Unavailable")}");
            GUILayout.Label($"Loaded scenes: {Read(() => string.Join(", ", World.LoadedScenes))}");
            if (GUILayout.Button("Capture world snapshot"))
            {
                ClearWorld();
                _message = Read(() =>
                {
                    _world = World.Snapshot();
                    _worldCaptured = true;
                    return $"Captured {_world.Count} spawned objects.";
                });
            }

            if (!_worldCaptured)
            {
                GUILayout.Label("Capture a snapshot first. No live world scanning.");
                return;
            }

            GUILayout.Label("Snapshot only; refresh after changes.");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Search");
            var search = GUILayout.TextField(_worldSearch, 128);
            if (search != _worldSearch)
            {
                _worldSearch = search;
                _worldPage = 0;
            }

            GUILayout.EndHorizontal();
            var matches = _world.Where(obj => string.IsNullOrWhiteSpace(_worldSearch) ||
                obj.Name.IndexOf(_worldSearch, StringComparison.OrdinalIgnoreCase) >= 0 ||
                obj.Id.ToString().IndexOf(_worldSearch, StringComparison.OrdinalIgnoreCase) >= 0 ||
                obj.BehaviourTypes.Any(type => type.IndexOf(_worldSearch, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();

            int lastPage = Math.Max(0, (matches.Length - 1) / WorldPageSize);
            _worldPage = Math.Min(_worldPage, lastPage);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Previous"))
            {
                _worldPage = Math.Max(0, _worldPage - 1);
            }

            GUILayout.Label($"{matches.Length} matches | {_worldPage + 1}/{lastPage + 1}");
            if (GUILayout.Button("Next"))
            {
                _worldPage = Math.Min(lastPage, _worldPage + 1);
            }

            GUILayout.EndHorizontal();
            _worldScroll = GUILayout.BeginScrollView(_worldScroll);
            foreach (var obj in matches.Skip(_worldPage * WorldPageSize).Take(WorldPageSize))
            {
                if (GUILayout.Button($"{obj.Id}: {obj.Name}"))
                {
                    _worldSelected = obj;
                    if (obj.Item?.ItemId is int itemId)
                    {
                        ResolveDefinition(itemId);
                    }
                }
            }

            if (_worldSelected != null)
            {
                var obj = _worldSelected;
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"{obj.Name} | ID {obj.Id}");
                GUILayout.Label($"Scene: {obj.Scene}");
                GUILayout.Label($"Owner: {obj.OwnerId?.ToString() ?? "None"}");
                GUILayout.Label($"Player avatar: {obj.IsPlayerAvatar} | Scene object: {obj.IsSceneObject}");
                GUILayout.Label($"Position: {obj.Position:F2} | Rotation: {obj.Rotation.eulerAngles:F1}");
                if (obj.Item != null)
                {
                    GUILayout.Label($"Native item: {ItemLabel(obj.Item.ItemId)}");
                    GUILayout.Label($"Item ID: {obj.Item.ItemId?.ToString() ?? "Unavailable"} | Amount: {obj.Item.Amount?.ToString() ?? "Unavailable"}");
                    GUILayout.Label($"Picked up: {obj.Item.IsPickedUp?.ToString() ?? "Unavailable"}");
                }

                if (obj.Creature != null)
                {
                    GUILayout.Label("Native creature");
                    GUILayout.Label($"Animal: {obj.Creature.IsAnimal?.ToString() ?? "Unavailable"} | Alive: {obj.Creature.IsAlive?.ToString() ?? "Unavailable"}");
                    GUILayout.Label($"Health: {Format(obj.Creature.Health)} / {Format(obj.Creature.MaxHealth)}");
                }
                foreach (var type in obj.BehaviourTypes)
                {
                    GUILayout.Label(type);
                }

                GUILayout.EndVertical();
            }

            GUILayout.EndScrollView();
        }

        private void ClearCatalog()
        {
            _catalog = Array.Empty<Item>();
            _definitions.Clear();
            _selectedItem = null;
            _itemPage = 0;
            _catalogCaptured = false;
        }

        private void ResolveDefinition(int id)
        {
            // Only resolve on capture/selection. Localization does not belong in every GUI frame.
            if (_definitions.TryGetValue(id, out var previous) && previous.HasLocalizedName)
            {
                return;
            }

            try
            {
                var item = Item.Get(id);
                if (item != null)
                {
                    _definitions[id] = item;
                }
            }
            catch (Exception)
            {
                // A missing definition must not hide the actual inventory slot.
            }
        }

        private string ItemLabel(int? id)
        {
            if (!id.HasValue)
            {
                return "Unknown item";
            }

            return _definitions.TryGetValue(id.Value, out var item)
                ? $"{item.Name} ({id.Value})"
                : $"Item {id.Value}";
        }

        private void DrawItems()
        {
            if (!Server.HasHostAuthority && Server.State != SessionState.Offline)
            {
                GUILayout.Label("Inspect item definitions offline or in a lobby you host.");
                return;
            }

            GUILayout.Label("Native item configuration catalog (read-only)");
            if (GUILayout.Button("Capture item catalog"))
            {
                ClearCatalog();
                _message = Read(() =>
                {
                    if (!Item.IsAvailable)
                    {
                        return "Item configuration provider unavailable.";
                    }

                    _catalog = Item.List;
                    foreach (var item in _catalog)
                    {
                        _definitions[item.Id] = item;
                    }

                    _catalogCaptured = true;
                    return $"Captured {_catalog.Count} unique item definitions.";
                });
            }

            if (!_catalogCaptured)
            {
                GUILayout.Label("Capture after the game has initialized its item configuration.");
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Search");
            var search = GUILayout.TextField(_itemSearch, 128);
            if (search != _itemSearch)
            {
                _itemSearch = search;
                _itemPage = 0;
            }

            GUILayout.EndHorizontal();
            string query = _itemSearch.Trim();
            var matches = _catalog.Where(item => query.Length == 0 ||
                item.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                item.AssetName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                item.Category.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                item.Id.ToString(CultureInfo.InvariantCulture) == query).ToArray();
            int last = Math.Max(0, (matches.Length - 1) / WorldPageSize);
            _itemPage = Math.Min(_itemPage, last);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Previous"))
            {
                _itemPage = Math.Max(0, _itemPage - 1);
                _itemsScroll = Vector2.zero;
            }

            GUILayout.Label($"{matches.Length}/{_catalog.Count} items | {_itemPage + 1}/{last + 1}");
            if (GUILayout.Button("Next"))
            {
                _itemPage = Math.Min(last, _itemPage + 1);
                _itemsScroll = Vector2.zero;
            }

            GUILayout.EndHorizontal();
            _itemsScroll = GUILayout.BeginScrollView(_itemsScroll);
            foreach (var item in matches.Skip(_itemPage * WorldPageSize).Take(WorldPageSize))
            {
                if (GUILayout.Button($"{item.Name} ({item.Id})"))
                {
                    _selectedItem = item;
                }
            }

            if (_selectedItem != null)
            {
                var item = _selectedItem;
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(item.Name);
                GUILayout.Label($"ID: {item.Id} | Asset: {item.AssetName}");
                GUILayout.Label($"Max stack: {item.MaxStackSize} | Flags: {item.Category}");
                GUILayout.Label($"Localized name: {item.HasLocalizedName}");
                GUILayout.Label(item.Description ?? "Description unavailable.");
                GUILayout.EndVertical();
            }

            GUILayout.EndScrollView();
        }

        private void DrawActivity()
        {
            if (!Server.HasHostAuthority && Server.State != SessionState.Offline)
            {
                _activity = Array.Empty<ActivityRecord>();
                GUILayout.Label("Host activity is unavailable in another host's lobby.");
                return;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh history"))
            {
                _activity = Activity.Records;
            }

            if (GUILayout.Button("Clear history"))
            {
                Activity.Clear();
                _activity = Array.Empty<ActivityRecord>();
            }

            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Event type");
            _activityKind = GUILayout.TextField(_activityKind, 64);
            GUILayout.Label("Client ID");
            _activityClient = GUILayout.TextField(_activityClient, 10, GUILayout.Width(75));
            if (GUILayout.Button("Reset filters", GUILayout.Width(100)))
            {
                _activityKind = "";
                _activityClient = "";
            }

            GUILayout.EndHorizontal();
            bool hasClient = !string.IsNullOrWhiteSpace(_activityClient);
            bool validClient = int.TryParse(_activityClient, out int clientId) && clientId >= 0;
            var matches = _activity.Where(record =>
                (string.IsNullOrWhiteSpace(_activityKind) || record.Kind.IndexOf(_activityKind.Trim(), StringComparison.OrdinalIgnoreCase) >= 0) &&
                (!hasClient || (validClient && record.ClientId == clientId))).ToArray();
            GUILayout.Label($"{matches.Length}/{_activity.Count} captured records | newest first");
            if (hasClient && !validClient)
            {
                GUILayout.Label("Enter a valid client ID or leave it blank.");
            }

            _activityScroll = GUILayout.BeginScrollView(_activityScroll);
            foreach (var record in matches.Reverse())
            {
                string aggregate = record.Count > 1 ? $" (x{record.Count}, since {record.FirstTimestampUtc.ToLocalTime():HH:mm:ss})" : "";
                GUILayout.Label($"{record.TimestampUtc.ToLocalTime():HH:mm:ss} [{record.Kind}]{aggregate} {record.Message}");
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
