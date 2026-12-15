using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

[assembly: InternalsVisibleTo("Claw.Tests.EditMode")]

namespace Claw
{
    public sealed class SaveEntry
    {
        public string nodeId, parentId, branchId;
        public long createdAt;
        public int day, money, overdueCount;
        public float reputation, grudge, rumor;
        public int? endingDay;

        public SaveEntry Copy() => (SaveEntry)MemberwiseClone();
    }

    public sealed class SaveNode
    {
        public SaveEntry entry;
        public GameState state;
    }

    public sealed class SaveIndex
    {
        public string lastPlayedNodeId;
        public List<SaveEntry> nodes = new();
    }

    /// <summary>Stores immutable morning snapshots and atomically commits the slot index last.</summary>
    public sealed class SaveTree
    {
        readonly string _directory, _indexPath;
        SaveIndex _index;
        public int Slot { get; }
        public IReadOnlyList<SaveEntry> Nodes => _index.nodes;
        public string LastPlayedNodeId => _index.lastPlayedNodeId;
        public SaveEntry LastPlayed => Find(LastPlayedNodeId);
        public SaveEntry Find(string id) => _index.nodes.Find(entry => entry.nodeId == id);

        public SaveTree(string root, int slot)
        {
            if (slot < 1 || slot > BalanceConfig.SaveSlots) throw new ArgumentOutOfRangeException(nameof(slot));
            Slot = slot;
            _directory = Path.Combine(root, $"slot{slot}");
            _indexPath = Path.Combine(_directory, "tree.json");
            _index = Recover();
        }

        public SaveEntry SaveMorning(GameState state, string parentId, bool replaceSlot = false)
        {
            if (state.version != BalanceConfig.SaveVersion || state.day < 1 ||
                state.morningProcessedDay != state.day || state.shutdownDay.HasValue)
                throw new InvalidOperationException("아침 처리를 마친 상태만 저장할 수 있어요.");
            var parent = Find(parentId);
            if (parentId != null && (parent == null || parent.day + 1 != state.day))
                throw new InvalidOperationException("이전 아침 저장을 찾을 수 없어요.");
            if (parent == null && (state.day != 1 || (_index.nodes.Count > 0 && !replaceSlot)) ||
                parent != null && replaceSlot)
                throw new InvalidOperationException("새 슬롯은 1일차부터 저장할 수 있어요.");

            bool fork = parent == null || Nodes.Any(entry => entry.parentId == parent.nodeId);
            var entry = new SaveEntry
            {
                nodeId = NewId(), parentId = parentId, branchId = fork ? NewId() : parent.branchId,
                createdAt = DateTime.UtcNow.Ticks, day = state.day, money = state.money, overdueCount = state.overdueCount,
                reputation = state.reputation, grudge = state.Grudge, rumor = state.rumor
            };
            var next = new SaveIndex { lastPlayedNodeId = entry.nodeId };
            if (!replaceSlot) next.nodes.AddRange(Nodes);
            next.nodes.Add(entry);

            WriteAtomic(NodePath(entry.nodeId), new SaveNode { entry = entry, state = state });
            Commit(next);
            return entry;
        }

        public bool TryRead(string id, out GameState state, out SaveEntry fallback)
        {
            state = null;
            fallback = null;
            var requested = Find(id);
            if (requested == null) return false;
            if (ReadNode(id, out var node) && Loadable(node, requested))
            {
                if (node.state.version < BalanceConfig.SaveVersion)
                {
                    Upgrade(node.state);
                    // Persist the one-time conversion so later opens read the same morning plan.
                    try { WriteAtomic(NodePath(id), node); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                    {
                        fallback = FindReadableParent(id);
                        return false;
                    }
                }
                state = node.state;
                return true;
            }

            fallback = FindReadableParent(id);
            return false;
        }

        public SaveEntry FindReadableParent(string id)
        {
            var requested = Find(id);
            if (requested == null) return null;
            var ancestor = Find(requested.parentId);
            while (ancestor != null && ancestor.branchId == requested.branchId)
            {
                if (IsReadable(ancestor)) return ancestor;
                ancestor = Find(ancestor.parentId);
            }
            return null;
        }

        public bool IsReadable(SaveEntry entry) =>
            ReadNode(entry.nodeId, out var node) && Loadable(node, entry);

        public void MarkPlayed(string id)
        {
            if (LastPlayedNodeId == id) return;
            if (!TryRead(id, out _, out _)) throw new InvalidOperationException("이 저장은 열 수 없어요.");
            Commit(new SaveIndex { lastPlayedNodeId = id, nodes = _index.nodes });
        }

        public void MarkEnding(string id, int day)
        {
            if (Find(id) == null) return;
            var nodes = Nodes.Select(entry => entry.Copy()).ToList();
            var reached = nodes.Find(entry => entry.nodeId == id);
            reached.endingDay = day;
            Commit(new SaveIndex { lastPlayedNodeId = LastPlayedNodeId, nodes = nodes });
            if (ReadNode(id, out var node))
            {
                node.entry.endingDay = day;
                WriteAtomic(NodePath(id), node);
            }
        }

        public bool CanPrune(string protectedId) => OldestPrunableBranch(protectedId) != null;

        public bool PruneOldestBranch(string protectedId)
        {
            string branch = OldestPrunableBranch(protectedId);
            if (branch == null) return false;
            var nodes = Nodes.ToList();
            var remove = new List<SaveEntry>();
            SaveEntry leaf;
            while ((leaf = nodes.Find(entry => entry.branchId == branch && entry.nodeId != protectedId &&
                !nodes.Any(child => child.parentId == entry.nodeId))) != null)
            {
                remove.Add(leaf);
                nodes.Remove(leaf);
            }
            string last = LastPlayedNodeId;
            while (remove.Exists(entry => entry.nodeId == last)) last = Find(last).parentId;
            Commit(new SaveIndex { lastPlayedNodeId = last, nodes = nodes });
            foreach (var entry in remove) File.Delete(NodePath(entry.nodeId));
            return true;
        }

        string OldestPrunableBranch(string protectedId) => Nodes
            .Where(entry => entry.nodeId != protectedId && !Nodes.Any(child => child.parentId == entry.nodeId))
            .OrderBy(leaf => Nodes.Where(entry => entry.branchId == leaf.branchId).Min(entry => entry.createdAt))
            .Select(entry => entry.branchId).FirstOrDefault();

        SaveIndex Recover()
        {
            if (!Directory.Exists(_directory)) return new SaveIndex();
            foreach (var temp in Directory.EnumerateFiles(_directory, "*.tmp")) File.Delete(temp);

            if (!File.Exists(_indexPath))
            {
                // With no committed index, any node file is an interrupted first save.
                RemoveOrphans(new SaveIndex());
                return new SaveIndex();
            }

            if (!TryReadFile(_indexPath, out SaveIndex index) || !ValidIndex(index))
            {
                index = new SaveIndex();
                foreach (var path in Directory.EnumerateFiles(_directory, "node_*.json"))
                {
                    var id = Path.GetFileNameWithoutExtension(path).Substring("node_".Length);
                    if (ReadNode(id, out var node)) index.nodes.Add(node.entry);
                }
                RepairLinks(index, index.nodes.Where(entry => entry.parentId != null &&
                    !index.nodes.Exists(parent => parent.nodeId == entry.parentId))
                    .Select(entry => entry.parentId).ToHashSet());
                index.lastPlayedNodeId = index.nodes.OrderByDescending(entry => entry.createdAt).FirstOrDefault()?.nodeId;
                WriteAtomic(_indexPath, index);
                return index;
            }

            var missing = index.nodes.Where(entry => !File.Exists(NodePath(entry.nodeId)))
                .Select(entry => entry.nodeId).ToHashSet();
            if (missing.Count > 0)
            {
                RepairLinks(index, missing);
                WriteAtomic(_indexPath, index);
            }
            RemoveOrphans(index);
            return index;
        }

        void RepairLinks(SaveIndex index, HashSet<string> missing)
        {
            var parents = index.nodes.ToDictionary(entry => entry.nodeId, entry => entry.parentId);
            string LiveAncestor(string id)
            {
                while (id != null && missing.Contains(id))
                    id = parents.TryGetValue(id, out string parentId) ? parentId : null;
                return id;
            }

            index.lastPlayedNodeId = LiveAncestor(index.lastPlayedNodeId);
            index.nodes.RemoveAll(entry => missing.Contains(entry.nodeId));
            foreach (var entry in index.nodes)
            {
                string parent = LiveAncestor(entry.parentId);
                if (entry.parentId == parent) continue;
                entry.parentId = parent;
                if (!ReadNode(entry.nodeId, out var node)) continue;
                node.entry.parentId = parent;
                WriteAtomic(NodePath(entry.nodeId), node);
            }
        }

        void RemoveOrphans(SaveIndex index)
        {
            var members = index.nodes.Select(entry => $"node_{entry.nodeId}.json").ToHashSet();
            foreach (var path in Directory.EnumerateFiles(_directory, "node_*.json"))
                if (!members.Contains(Path.GetFileName(path))) File.Delete(path);
        }

        static bool ValidIndex(SaveIndex index)
        {
            if (index?.nodes == null || index.nodes.Any(entry => !ValidEntry(entry))) return false;
            var ids = new HashSet<string>();
            if (index.nodes.Any(entry => !ids.Add(entry.nodeId))) return false;
            if (index.lastPlayedNodeId != null && !ids.Contains(index.lastPlayedNodeId)) return false;
            var entries = index.nodes.ToDictionary(entry => entry.nodeId);
            return index.nodes.All(entry => entry.parentId == null ||
                (entries.TryGetValue(entry.parentId, out var parent) && parent.day < entry.day));
        }

        static bool ValidEntry(SaveEntry entry) => entry != null && entry.day > 0 && entry.createdAt > 0 &&
            ValidId(entry.nodeId) && ValidId(entry.branchId) && (entry.parentId == null || ValidId(entry.parentId));
        static bool ValidId(string id) => Guid.TryParseExact(id, "N", out _);
        static string NewId() => Guid.NewGuid().ToString("N");

        bool ReadNode(string id, out SaveNode node)
        {
            node = null;
            if (!ValidId(id)) return false;
            string path = NodePath(id);
            return (TryReadFile(path, out node) || TryReadVersionOne(path, out node)) &&
                ValidEntry(node?.entry) && node.entry.nodeId == id && node.state != null;
        }

        static bool TryReadVersionOne(string path, out SaveNode node)
        {
            node = null;
            try
            {
                using var stream = File.OpenRead(path);
                using var json = JsonReaderWriterFactory.CreateJsonReader(stream, XmlDictionaryReaderQuotas.Max);
                var root = XElement.Load(json);
                var state = root.Element("state");
                if (state?.Element("version")?.Value != "1") return false;
                // Version 1 only had a string placeholder. Discard it before deserializing the node.
                state.Element("today")?.Element("schedule")?.Remove();
                using var normalized = root.CreateReader();
                node = (SaveNode)new DataContractJsonSerializer(typeof(SaveNode)).ReadObject(normalized);
                return node != null;
            }
            catch (Exception error) when (error is IOException or SerializationException or XmlException or FormatException)
            {
                return false;
            }
        }

        static void Upgrade(GameState state)
        {
            if (state.version == 1)
            {
                state.today.schedule = CustomerSpawner.Generate(state);
                state.version = 2;
            }

            // DataContractJsonSerializer skips constructors and field initializers for these types.
            state.tools = new ToolStock();
            state.ghosts = new List<GhostState>();
            state.night = new NightState();
            state.pendingPenaltyRate = 0f;
            state.today.storyGhosts = Array.Empty<string>();
            state.today.omens = Array.Empty<string>();
            state.today.morningReviewOmen = null;
            state.today.closingOmen = null;
            state.today.ghostIncident = null;
            state.version = BalanceConfig.SaveVersion;
        }

        static bool Loadable(SaveNode node, SaveEntry entry)
        {
            var state = node.state;
            return (state.version is 1 or 2 || state.version == BalanceConfig.SaveVersion) && state.day == entry.day &&
                state.morningProcessedDay == state.day && !state.shutdownDay.HasValue &&
                state.coins != null && state.today != null && state.today.todos != null &&
                (state.version == 1 || state.today.schedule != null) &&
                (state.version < BalanceConfig.SaveVersion || (state.tools != null && state.tools.talisman >= 0 &&
                    state.today.storyGhosts != null && state.today.omens != null &&
                    state.night?.roster != null && state.night.roster.All(ghost => ghost != null) &&
                    state.ghosts != null && state.ghosts.All(ghost => !string.IsNullOrEmpty(ghost?.ghostId)) &&
                    state.ghosts.Select(ghost => ghost.ghostId).Distinct(StringComparer.Ordinal).Count() == state.ghosts.Count)) &&
                state.ledger != null && state.history != null && state.stock != null && state.parcels != null &&
                state.slots != null && state.machines != null &&
                state.machines.All(machine => machine?.prizes != null && machine.price > 0 &&
                    machine.prizes.All(prize => prize != null));
        }

        string NodePath(string id) => Path.Combine(_directory, $"node_{id}.json");

        void Commit(SaveIndex next)
        {
            WriteAtomic(_indexPath, next);
            _index = next;
        }

        internal static bool TryReadFile<T>(string path, out T value) where T : class
        {
            value = null;
            try
            {
                using var stream = File.OpenRead(path);
                value = (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
                return value != null;
            }
            catch (Exception error) when (error is IOException or SerializationException or XmlException or FormatException)
            {
                return false;
            }
        }

        static void WriteAtomic<T>(string path, T value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path.EndsWith("tree.json", StringComparison.Ordinal) ? path + ".tmp" : Path.ChangeExtension(path, ".tmp");
            try
            {
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
                    stream.Flush(true);
                }
                RetryAtomicCommit(() =>
                {
                    if (File.Exists(path)) File.Replace(temporary, path, null);
                    else File.Move(temporary, path);
                }, Thread.Sleep);
            }
            catch
            {
                try { File.Delete(temporary); }
                catch (IOException) { /* Preserve the original write error if cleanup is also locked. */ }
                catch (UnauthorizedAccessException) { }
                throw;
            }
        }

        internal static void RetryAtomicCommit(Action commit, Action<int> delay)
        {
            const int maxAttempts = 5;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    commit();
                    return;
                }
                catch (Exception error) when (attempt < maxAttempts && (error is IOException or UnauthorizedAccessException))
                {
                    delay(attempt * 50);
                }
            }
        }
    }
}
