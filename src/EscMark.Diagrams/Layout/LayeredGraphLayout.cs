namespace EscMark.Diagrams.Layout;

internal sealed class LayeredGraphLayout
{
    public GraphLayoutResult Compute(
        IReadOnlyList<GraphLayoutNode> nodes,
        IReadOnlyList<GraphLayoutEdge> edges,
        LayoutDirection direction,
        double nodeSpacing = 44.0,
        double layerSpacing = 68.0,
        double padding = 32.0)
    {
        var nodeMap = new Dictionary<string, GraphLayoutNode>(nodes.Count, StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            nodeMap[node.Id] = node;
        }

        if (nodes.Count == 0)
        {
            return new GraphLayoutResult
            {
                Nodes = nodeMap,
                Edges = edges,
                Width = padding * 2,
                Height = padding * 2
            };
        }

        var workingEdges = new List<GraphLayoutEdge>(edges.Count);
        foreach (var edge in edges)
        {
            if (nodeMap.ContainsKey(edge.FromId) && nodeMap.ContainsKey(edge.ToId))
            {
                edge.IsReversed = false;
                workingEdges.Add(edge);
            }
        }

        ReverseCycleEdges(nodes, workingEdges);
        AssignLayers(nodes, workingEdges);

        var maxLayer = 0;
        foreach (var node in nodes)
        {
            if (node.Layer > maxLayer)
            {
                maxLayer = node.Layer;
            }
        }

        var layers = new List<List<GraphLayoutNode>>(maxLayer + 1);
        for (var i = 0; i <= maxLayer; i++)
        {
            layers.Add([]);
        }

        foreach (var node in nodes)
        {
            layers[node.Layer].Add(node);
        }

        for (var i = 0; i < layers.Count; i++)
        {
            for (var j = 0; j < layers[i].Count; j++)
            {
                layers[i][j].Order = j;
            }
        }

        MinimizeCrossings(layers, workingEdges, passes: 4);

        var isHorizontal = direction is LayoutDirection.LeftRight or LayoutDirection.RightLeft;
        var extraLabelGap = ComputeExtraLabelGap(workingEdges, isHorizontal);
        var effectiveLayerSpacing = layerSpacing + extraLabelGap;

        var layerPrimarySizes = new double[layers.Count];
        var layerCrossSizes = new double[layers.Count];
        double maxCrossSize = 0;

        for (var i = 0; i < layers.Count; i++)
        {
            double maxPrimary = 0;
            double totalCross = 0;
            var layer = layers[i];
            for (var j = 0; j < layer.Count; j++)
            {
                var node = layer[j];
                var primary = isHorizontal ? node.Width : node.Height;
                var cross = isHorizontal ? node.Height : node.Width;
                if (primary > maxPrimary)
                {
                    maxPrimary = primary;
                }

                totalCross += cross;
                if (j > 0)
                {
                    totalCross += nodeSpacing;
                }
            }

            layerPrimarySizes[i] = maxPrimary;
            layerCrossSizes[i] = totalCross;
            if (totalCross > maxCrossSize)
            {
                maxCrossSize = totalCross;
            }
        }

        double totalPrimary = 0;
        for (var i = 0; i < layers.Count; i++)
        {
            totalPrimary += layerPrimarySizes[i];
            if (i > 0)
            {
                totalPrimary += effectiveLayerSpacing;
            }
        }

        double primaryCursor = padding;
        for (var i = 0; i < layers.Count; i++)
        {
            var layerIndex = direction is LayoutDirection.BottomUp or LayoutDirection.RightLeft
                ? layers.Count - 1 - i
                : i;
            var layer = layers[layerIndex];
            var layerPrimary = layerPrimarySizes[layerIndex];
            var layerCross = layerCrossSizes[layerIndex];
            var crossCursor = padding + ((maxCrossSize - layerCross) / 2.0);

            for (var j = 0; j < layer.Count; j++)
            {
                var node = layer[j];
                var cross = isHorizontal ? node.Height : node.Width;
                if (isHorizontal)
                {
                    node.CenterX = primaryCursor + (layerPrimary / 2.0);
                    node.CenterY = crossCursor + (cross / 2.0);
                }
                else
                {
                    node.CenterX = crossCursor + (cross / 2.0);
                    node.CenterY = primaryCursor + (layerPrimary / 2.0);
                }

                crossCursor += cross + nodeSpacing;
            }

            primaryCursor += layerPrimary + effectiveLayerSpacing;
        }

        var width = (isHorizontal ? totalPrimary : maxCrossSize) + (padding * 2.0);
        var height = (isHorizontal ? maxCrossSize : totalPrimary) + (padding * 2.0);

        return new GraphLayoutResult
        {
            Nodes = nodeMap,
            Edges = workingEdges,
            Width = width,
            Height = height
        };
    }

    private static double ComputeExtraLabelGap(List<GraphLayoutEdge> edges, bool isHorizontal)
    {
        double maxLabel = 0;
        foreach (var edge in edges)
        {
            var size = isHorizontal ? edge.LabelWidth : edge.LabelHeight;
            if (size > maxLabel)
            {
                maxLabel = size;
            }
        }

        return maxLabel > 0 ? System.Math.Min(maxLabel * 0.45, 42.0) : 0;
    }

    private static void ReverseCycleEdges(IReadOnlyList<GraphLayoutNode> nodes, List<GraphLayoutEdge> edges)
    {
        var outgoing = new Dictionary<string, List<GraphLayoutEdge>>(nodes.Count, StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            outgoing[node.Id] = [];
        }

        foreach (var edge in edges)
        {
            if (string.Equals(edge.FromId, edge.ToId, StringComparison.Ordinal))
            {
                continue;
            }

            outgoing[edge.FromId].Add(edge);
        }

        var state = new Dictionary<string, int>(nodes.Count, StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            if (state.GetValueOrDefault(node.Id, 0) == 0)
            {
                DfsCycleCheck(node.Id, outgoing, state);
            }
        }
    }

    private static void DfsCycleCheck(
        string nodeId,
        Dictionary<string, List<GraphLayoutEdge>> outgoing,
        Dictionary<string, int> state)
    {
        state[nodeId] = 1; // visiting
        var list = outgoing[nodeId];
        for (var i = 0; i < list.Count; i++)
        {
            var edge = list[i];
            var targetState = state.GetValueOrDefault(edge.ToId, 0);
            if (targetState == 1)
            {
                edge.IsReversed = true;
            }
            else if (targetState == 0)
            {
                DfsCycleCheck(edge.ToId, outgoing, state);
            }
        }

        state[nodeId] = 2; // visited
    }

    private static void AssignLayers(IReadOnlyList<GraphLayoutNode> nodes, List<GraphLayoutEdge> edges)
    {
        var indegree = new Dictionary<string, int>(nodes.Count, StringComparer.Ordinal);
        var outgoing = new Dictionary<string, List<string>>(nodes.Count, StringComparer.Ordinal);
        var nodeMap = new Dictionary<string, GraphLayoutNode>(nodes.Count, StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            indegree[node.Id] = 0;
            outgoing[node.Id] = [];
            nodeMap[node.Id] = node;
            node.Layer = 0;
        }

        foreach (var edge in edges)
        {
            if (string.Equals(edge.FromId, edge.ToId, StringComparison.Ordinal))
            {
                continue;
            }

            var from = edge.IsReversed ? edge.ToId : edge.FromId;
            var to = edge.IsReversed ? edge.FromId : edge.ToId;
            outgoing[from].Add(to);
            indegree[to]++;
        }

        var queue = new Queue<string>();
        foreach (var node in nodes)
        {
            if (indegree[node.Id] == 0)
            {
                queue.Enqueue(node.Id);
            }
        }

        while (queue.Count > 0)
        {
            var currentId = queue.Dequeue();
            var currentLayer = nodeMap[currentId].Layer;
            var neighbors = outgoing[currentId];
            for (var i = 0; i < neighbors.Count; i++)
            {
                var nextId = neighbors[i];
                var nextNode = nodeMap[nextId];
                if (currentLayer + 1 > nextNode.Layer)
                {
                    nextNode.Layer = currentLayer + 1;
                }

                indegree[nextId]--;
                if (indegree[nextId] == 0)
                {
                    queue.Enqueue(nextId);
                }
            }
        }
    }

    private static void MinimizeCrossings(List<List<GraphLayoutNode>> layers, List<GraphLayoutEdge> edges, int passes)
    {
        if (layers.Count <= 1)
        {
            return;
        }

        var predecessors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var successors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var nodeMap = new Dictionary<string, GraphLayoutNode>(StringComparer.Ordinal);

        foreach (var layer in layers)
        {
            foreach (var node in layer)
            {
                nodeMap[node.Id] = node;
                predecessors[node.Id] = [];
                successors[node.Id] = [];
            }
        }

        foreach (var edge in edges)
        {
            if (string.Equals(edge.FromId, edge.ToId, StringComparison.Ordinal))
            {
                continue;
            }

            var from = edge.IsReversed ? edge.ToId : edge.FromId;
            var to = edge.IsReversed ? edge.FromId : edge.ToId;
            successors[from].Add(to);
            predecessors[to].Add(from);
        }

        for (var pass = 0; pass < passes; pass++)
        {
            for (var i = 1; i < layers.Count; i++)
            {
                SortLayerByBarycenter(layers[i], predecessors, nodeMap);
            }

            for (var i = layers.Count - 2; i >= 0; i--)
            {
                SortLayerByBarycenter(layers[i], successors, nodeMap);
            }
        }
    }

    private static void SortLayerByBarycenter(
        List<GraphLayoutNode> layer,
        Dictionary<string, List<string>> neighbors,
        Dictionary<string, GraphLayoutNode> nodeMap)
    {
        var scored = new List<(GraphLayoutNode Node, double Score)>(layer.Count);
        for (var i = 0; i < layer.Count; i++)
        {
            var node = layer[i];
            var adj = neighbors[node.Id];
            if (adj.Count == 0)
            {
                scored.Add((node, node.Order));
                continue;
            }

            double sum = 0;
            for (var j = 0; j < adj.Count; j++)
            {
                sum += nodeMap[adj[j]].Order;
            }

            scored.Add((node, sum / adj.Count));
        }

        scored.Sort(static (a, b) =>
        {
            var cmp = a.Score.CompareTo(b.Score);
            return cmp != 0 ? cmp : a.Node.Order.CompareTo(b.Node.Order);
        });

        for (var i = 0; i < scored.Count; i++)
        {
            layer[i] = scored[i].Node;
            layer[i].Order = i;
        }
    }
}
