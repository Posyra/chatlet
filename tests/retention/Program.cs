using Graphs;

// Report type names on short retaining paths. No object contents, addresses, user data or files leave the test runner.
var graph = new GCHeapDump(args.Single()).MemoryGraph;
var size = (int)graph.NodeIndexLimit;
var parents = new int[size];
Array.Fill(parents, -1);
var storage = graph.AllocNodeStorage();
var type = graph.AllocTypeNodeStorage();
var names = new string[(int)graph.NodeTypeIndexLimit];
string Name(int index)
{
    var node = graph.GetNode((NodeIndex)index, storage);
    return names[(int)node.TypeIndex] ??= node.GetType(type).Name.Split(" (Bytes >")[0];
}
var pending = new Queue<int>();
var root = (int)graph.RootIndex;
parents[root] = root;
pending.Enqueue(root);
var selected = new HashSet<int>();
var targets = new HashSet<string> { "AvaloniaEdit.Editing.TextArea", "Posyra.Chatlet.Views.FloatingChat", "Posyra.Chatlet.Views.Composer", "Posyra.Chatlet.Views.BubbleView", "Posyra.Chatlet.Services.ChatSession", "Everywhere.Views.ChatTextEditor", "Posyra.Chatlet.Ui.FloatingStage", "Posyra.Chatlet.Views.Transcript", "Posyra.Chatlet.Views.TurnView" };
while (pending.TryDequeue(out var current))
{
    // Conditional weak-table values alone do not keep their keys alive.
    if (Name(current) == "[Dependent Handles]") continue;
    if (targets.Contains(Name(current))) selected.Add(current);
    var node = graph.GetNode((NodeIndex)current, storage);
    for (var next = node.GetFirstChildIndex(); next != NodeIndex.Invalid; next = node.GetNextChildIndex())
    {
        if (parents[(int)next] >= 0) continue;
        parents[(int)next] = current;
        pending.Enqueue((int)next);
    }
}
string PathTo(int index)
{
    var path = new List<string>();
    for (var position=index; position != root && position >= 0; position=parents[position])
    {
        var name = Name(position);
        if (name.Length > 145) name = name[..145];
        path.Add(name);
    }
    path.Reverse();
    return string.Join(" -> ",path);
}
Console.WriteLine($"Test UI reference graph: {size} nodes, {selected.Count} entries");
foreach (var chain in selected.Select(PathTo).Distinct().Take(28)) Console.WriteLine("UI root: " + chain);
var inputs = new HashSet<(int Target,int Source)>();
for (var i=0;i<size;i++)
{
    if (parents[i] < 0) continue;
    var node = graph.GetNode((NodeIndex)i,storage);
    for (var next=node.GetFirstChildIndex(); next != NodeIndex.Invalid; next=node.GetNextChildIndex())
        if (selected.Contains((int)next)) inputs.Add(((int)next,i));
}
foreach (var set in inputs.GroupBy(pair => Name(pair.Target)))
    Console.WriteLine("Direct references to " + set.Key + " from " + string.Join(", ",set.Select(pair => Name(pair.Source)).Distinct().Take(30)));
