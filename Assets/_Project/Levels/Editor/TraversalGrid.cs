using System.Collections.Generic;
using UnityEngine;

namespace Inanna.Levels.EditorTools
{
    /// <summary>
    /// Grade do chão da fase, com andares. Cada coluna (ponto do mapa visto de cima) guarda até
    /// <see cref="MaxLayers"/> pisos empilhados (layer Ground), e cada piso é uma posição própria ("célula").
    /// Assim um vestíbulo embaixo de uma arena (P7) é outro lugar. Para cada célula: altura do chão e se o corpo
    /// da Inanna cabe ali. Movimentos: andar, subir degrau, descer, cair de beirada e saltar vão com o dash.
    /// </summary>
    public sealed class TraversalGrid
    {
        public const int MaxLayers = 4;
        const float SameFloorTolerance = 0.05f;

        static readonly Vector2Int[] Neighbours =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
        };

        readonly TraversalSettings _settings;
        readonly Vector3 _origin;
        readonly int _width;
        readonly int _depth;
        readonly float _probeTop;
        readonly float _probeLength;
        readonly float[] _floorHeight; // NaN = não existe esse andar nessa coluna
        readonly bool[] _walkable;
        readonly RaycastHit[] _hits = new RaycastHit[32];

        public TraversalGrid(Bounds area, TraversalSettings settings)
        {
            _settings = settings;
            _origin = area.min;
            _width = Mathf.CeilToInt(area.size.x / settings.CellSize);
            _depth = Mathf.CeilToInt(area.size.z / settings.CellSize);
            _probeTop = area.max.y + 1f;
            _probeLength = area.size.y + 2f;
            _floorHeight = new float[_width * _depth * MaxLayers];
            _walkable = new bool[_floorHeight.Length];
        }

        public int CellCount => _walkable.Length;
        public float CellArea => _settings.CellSize * _settings.CellSize;

        /// <summary>Lê o chão e os obstáculos de novo. Chame depois de mudar a cena (ponte abaixada, porta aberta).</summary>
        public void Rebuild()
        {
            Physics.SyncTransforms();
            var heights = new List<float>(MaxLayers * 2);
            for (int z = 0; z < _depth; z++)
            for (int x = 0; x < _width; x++)
            {
                int column = Column(x, z);
                var probe = new Vector3(_origin.x + (x + 0.5f) * _settings.CellSize, _probeTop, _origin.z + (z + 0.5f) * _settings.CellSize);
                int count = Physics.RaycastNonAlloc(probe, Vector3.down, _hits, _probeLength, _settings.FloorMask, QueryTriggerInteraction.Ignore);

                // Topos de piso, do mais alto para o mais baixo, sem repetir o mesmo andar.
                heights.Clear();
                for (int i = 0; i < count; i++) heights.Add(_hits[i].point.y);
                heights.Sort((a, b) => b.CompareTo(a));

                int layer = 0;
                float previous = float.PositiveInfinity;
                foreach (float h in heights)
                {
                    if (layer >= MaxLayers) break;
                    // Piso a menos de um degrau abaixo de outro (ex.: chão por baixo do pé de uma rampa) não é outro
                    // andar: o corpo fica no de cima.
                    if (previous - h <= Mathf.Max(SameFloorTolerance, _settings.StepHeight)) continue;
                    previous = h;
                    int cell = column * MaxLayers + layer++;
                    _floorHeight[cell] = h;
                    _walkable[cell] = BodyFits(new Vector3(probe.x, h, probe.z));
                }
                for (; layer < MaxLayers; layer++)
                {
                    int cell = column * MaxLayers + layer;
                    _floorHeight[cell] = float.NaN;
                    _walkable[cell] = false;
                }
            }
        }

        public Vector3 FeetPosition(int cell)
        {
            int column = cell / MaxLayers;
            int x = column % _width;
            int z = column / _width;
            return new Vector3(_origin.x + (x + 0.5f) * _settings.CellSize, _floorHeight[cell], _origin.z + (z + 0.5f) * _settings.CellSize);
        }

        /// <summary>Células andáveis (de qualquer andar) num raio horizontal em volta de um ponto.</summary>
        public IEnumerable<int> WalkableCellsAround(Vector3 center, float radius)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt((center.x - radius - _origin.x) / _settings.CellSize));
            int maxX = Mathf.Min(_width - 1, Mathf.FloorToInt((center.x + radius - _origin.x) / _settings.CellSize));
            int minZ = Mathf.Max(0, Mathf.FloorToInt((center.z - radius - _origin.z) / _settings.CellSize));
            int maxZ = Mathf.Min(_depth - 1, Mathf.FloorToInt((center.z + radius - _origin.z) / _settings.CellSize));
            float radiusSqr = radius * radius;

            for (int z = minZ; z <= maxZ; z++)
            for (int x = minX; x <= maxX; x++)
            for (int layer = 0; layer < MaxLayers; layer++)
            {
                int cell = Column(x, z) * MaxLayers + layer;
                if (!_walkable[cell]) continue;
                var feet = FeetPosition(cell);
                float dx = feet.x - center.x, dz = feet.z - center.z;
                if (dx * dx + dz * dz <= radiusSqr) yield return cell;
            }
        }

        /// <summary>Busca em largura a partir de uma célula, respeitando degrau, queda máxima, beiradas e dash.</summary>
        public Reachability Explore(int startCell)
        {
            var parent = new int[_walkable.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = -1;

            var queue = new Queue<int>();
            var successors = new List<int>(16);
            // Saltos com dash ficam guardados e só são usados quando não sobra nada a pé, o mais curto primeiro.
            // Assim a rota só pula vão que não dá para contornar, e pelo ponto mais estreito.
            var pendingDashes = new List<(int from, int to, float length)>();
            parent[startCell] = startCell;
            queue.Enqueue(startCell);

            while (true)
            {
                while (queue.Count > 0)
                {
                    int cell = queue.Dequeue();
                    CollectSuccessors(cell, successors);
                    var from = FeetPosition(cell);
                    foreach (int next in successors)
                    {
                        if (parent[next] != -1) continue;
                        var to = FeetPosition(next);
                        if (IsDashEdge(from, to))
                        {
                            pendingDashes.Add((cell, next, HorizontalDistance(from, to)));
                            continue;
                        }
                        parent[next] = cell;
                        queue.Enqueue(next);
                    }
                }

                int shortest = -1;
                for (int i = 0; i < pendingDashes.Count; i++)
                {
                    if (parent[pendingDashes[i].to] != -1) continue;
                    if (shortest < 0 || pendingDashes[i].length < pendingDashes[shortest].length) shortest = i;
                }
                if (shortest < 0) break;
                var dash = pendingDashes[shortest];
                pendingDashes.RemoveAt(shortest);
                parent[dash.to] = dash.from;
                queue.Enqueue(dash.to);
            }
            return new Reachability(this, parent);
        }

        /// <summary>
        /// Busca de trás para frente: marca toda célula de onde dá para chegar em algum dos alvos.
        /// Uma célula alcançável a partir do começo e fora deste conjunto é um lugar onde o jogador fica preso.
        /// </summary>
        public bool[] CellsThatCanReach(IEnumerable<int> goals)
        {
            var predecessors = BuildPredecessors(out var firstPredecessor);
            var canReach = new bool[_walkable.Length];
            var queue = new Queue<int>();
            foreach (int goal in goals)
            {
                if (canReach[goal]) continue;
                canReach[goal] = true;
                queue.Enqueue(goal);
            }

            while (queue.Count > 0)
            {
                int cell = queue.Dequeue();
                for (int i = firstPredecessor[cell]; i < firstPredecessor[cell + 1]; i++)
                {
                    int previous = predecessors[i];
                    if (canReach[previous]) continue;
                    canReach[previous] = true;
                    queue.Enqueue(previous);
                }
            }
            return canReach;
        }

        /// <summary>Aresta longa na mesma altura: só existe por causa do dash (andar e cair ligam vizinhos próximos).</summary>
        bool IsDashEdge(Vector3 from, Vector3 to) => CharacterControllerWalker.IsDashJump(from, to, _settings.StepHeight);

        static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Para onde dá para ir a partir de uma célula: andando, subindo degrau, descendo, caindo de beirada ou com dash.</summary>
        void CollectSuccessors(int cell, List<int> result)
        {
            result.Clear();
            if (!_walkable[cell]) return;
            int column = cell / MaxLayers;
            int x = column % _width;
            int z = column / _width;
            float height = _floorHeight[cell];

            foreach (var offset in Neighbours)
            {
                int nx = x + offset.x, nz = z + offset.y;
                if (!InBounds(nx, nz)) continue;
                bool diagonal = offset.x != 0 && offset.y != 0;

                int next = MovableLayer(height, Column(nx, nz));
                if (next >= 0)
                {
                    // Diagonal só se os dois vizinhos retos também passarem (não corta quina de parede).
                    if (diagonal && (MovableLayer(height, Column(nx, z)) < 0 || MovableLayer(height, Column(x, nz)) < 0)) continue;
                    result.Add(next);
                    continue;
                }
                if (!diagonal && TryDropOffLedge(height, x, z, offset, out int landing)) result.Add(landing);
                if (TryDashAcrossGap(height, x, z, offset, out int dashLanding)) result.Add(dashLanding);
            }
        }

        /// <summary>Andar da coluna vizinha para onde dá para ir andando (degrau para cima, queda para baixo); -1 se nenhum.</summary>
        int MovableLayer(float fromHeight, int column)
        {
            int best = -1;
            float bestDiff = float.MaxValue;
            for (int layer = 0; layer < MaxLayers; layer++)
            {
                int cell = column * MaxLayers + layer;
                float rise = _floorHeight[cell] - fromHeight;
                if (float.IsNaN(rise) || rise > _settings.StepHeight) continue; // teto ou andar de cima
                // O primeiro piso ao alcance dos pés segura o corpo: não dá para atravessá-lo até um andar mais baixo,
                // mesmo que ele não caiba o corpo (ex.: colado na parede).
                if (!_walkable[cell] || -rise > _settings.MaxDropHeight) return -1;
                float diff = Mathf.Abs(rise);
                if (diff < bestDiff) { bestDiff = diff; best = cell; }
                break;
            }
            return best;
        }

        /// <summary>Coluna sem piso na altura de quem pula (buraco ou chão bem mais baixo): é um vão, não parede.</summary>
        bool IsGap(float fromHeight, int column)
        {
            for (int layer = 0; layer < MaxLayers; layer++)
            {
                float h = _floorHeight[column * MaxLayers + layer];
                if (float.IsNaN(h)) continue;
                if (h > fromHeight - _settings.StepHeight) return false; // tem chão (ou parede) nessa altura
            }
            return true;
        }

        /// <summary>Arestas invertidas em formato compacto: os antecessores de c ficam em [first[c], first[c+1]).</summary>
        int[] BuildPredecessors(out int[] first)
        {
            var from = new List<int>();
            var to = new List<int>();
            var successors = new List<int>(16);
            var count = new int[_walkable.Length + 1];

            for (int cell = 0; cell < _walkable.Length; cell++)
            {
                CollectSuccessors(cell, successors);
                foreach (int next in successors)
                {
                    from.Add(cell);
                    to.Add(next);
                    count[next]++;
                }
            }

            first = new int[_walkable.Length + 1];
            for (int cell = 0; cell < _walkable.Length; cell++) first[cell + 1] = first[cell] + count[cell];

            var fill = (int[])first.Clone();
            var predecessors = new int[from.Count];
            for (int i = 0; i < from.Count; i++) predecessors[fill[to[i]]++] = from[i];
            return predecessors;
        }

        /// <summary>
        /// Andar para fora de uma beirada: o corpo passa no ar (na altura de onde saiu) e pousa no primeiro piso
        /// andável lá embaixo, até um diâmetro de distância na mesma direção.
        /// </summary>
        bool TryDropOffLedge(float fromHeight, int x, int z, Vector2Int direction, out int landing)
        {
            landing = -1;
            int nx = x + direction.x, nz = z + direction.y;
            if (!InBounds(nx, nz) || !IsGap(fromHeight, Column(nx, nz))) return false;
            if (!BodyFits(ColumnPoint(nx, nz, fromHeight))) return false;

            int maxCells = Mathf.CeilToInt(_settings.AgentRadius * 2f / _settings.CellSize) + 1;
            for (int k = 1; k <= maxCells; k++)
            {
                int cx = x + direction.x * k, cz = z + direction.y * k;
                if (!InBounds(cx, cz)) return false;
                int candidate = HighestWalkableBelow(fromHeight - _settings.StepHeight, fromHeight - _settings.MaxDropHeight, Column(cx, cz));
                if (candidate >= 0) { landing = candidate; return true; }
            }
            return false;
        }

        /// <summary>
        /// Salto com dash sobre um vão: sai na altura atual, passa no ar (corpo livre em cada coluna do caminho) e
        /// pousa no primeiro piso na mesma altura, até o alcance do dash medido. Parede no caminho não é vão: não pula.
        /// </summary>
        bool TryDashAcrossGap(float fromHeight, int x, int z, Vector2Int direction, out int landing)
        {
            landing = -1;
            if (_settings.DashReach <= 0f) return false;
            int nx = x + direction.x, nz = z + direction.y;
            if (!InBounds(nx, nz) || !IsGap(fromHeight, Column(nx, nz))) return false;

            float stepLength = _settings.CellSize * (direction.x != 0 && direction.y != 0 ? 1.41421356f : 1f);
            int maxSteps = Mathf.FloorToInt(_settings.DashReach / stepLength);
            for (int k = 1; k <= maxSteps; k++)
            {
                int cx = x + direction.x * k, cz = z + direction.y * k;
                if (!InBounds(cx, cz)) return false;
                int column = Column(cx, cz);
                int candidate = SameHeightWalkable(fromHeight, column);
                if (candidate >= 0)
                {
                    if (k < 2) return false; // vizinho direto não é salto
                    landing = candidate;
                    return true;
                }
                if (!IsGap(fromHeight, column) || !BodyFits(ColumnPoint(cx, cz, fromHeight))) return false;
            }
            return false;
        }

        int SameHeightWalkable(float height, int column)
        {
            for (int layer = 0; layer < MaxLayers; layer++)
            {
                int cell = column * MaxLayers + layer;
                if (_walkable[cell] && Mathf.Abs(_floorHeight[cell] - height) <= _settings.StepHeight) return cell;
            }
            return -1;
        }

        int HighestWalkableBelow(float top, float bottom, int column)
        {
            for (int layer = 0; layer < MaxLayers; layer++) // andares vêm do mais alto para o mais baixo
            {
                int cell = column * MaxLayers + layer;
                float h = _floorHeight[cell];
                if (float.IsNaN(h) || h > top) continue;
                if (h < bottom) return -1;
                return _walkable[cell] ? cell : -1;
            }
            return -1;
        }

        static readonly Collider[] EnemyLayerHits = new Collider[16];

        bool BodyFits(Vector3 feet)
        {
            float radius = _settings.AgentRadius;
            // A esfera de baixo começa acima do degrau: obstáculos menores que ele dão para subir.
            var bottom = feet + Vector3.up * (_settings.StepHeight + radius);
            var top = feet + Vector3.up * Mathf.Max(_settings.AgentHeight - radius, _settings.StepHeight + radius);
            if (Physics.CheckCapsule(bottom, top, radius, _settings.ObstacleMask, QueryTriggerInteraction.Ignore)) return false;

            // Na layer Enemy, inimigo (com Health) não bloqueia: o validador assume que foi derrotado.
            // O resto dessa layer (alavanca, parede falsa) é sólido.
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, EnemyLayerHits, _settings.EnemyLayerMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!EnemyLayerHits[i].GetComponentInParent<Inanna.Combat.Health>()) return false;
            return true;
        }

        Vector3 ColumnPoint(int x, int z, float height) =>
            new Vector3(_origin.x + (x + 0.5f) * _settings.CellSize, height, _origin.z + (z + 0.5f) * _settings.CellSize);

        bool InBounds(int x, int z) => x >= 0 && x < _width && z >= 0 && z < _depth;

        int Column(int x, int z) => z * _width + x;
    }

    /// <summary>Resultado de uma exploração: o que foi alcançado e o caminho até cada célula.</summary>
    public sealed class Reachability
    {
        readonly TraversalGrid _grid;
        readonly int[] _parent;

        public Reachability(TraversalGrid grid, int[] parent)
        {
            _grid = grid;
            _parent = parent;
        }

        public bool IsReached(int cell) => _parent[cell] != -1;

        public IEnumerable<int> ReachedCells
        {
            get
            {
                for (int cell = 0; cell < _parent.Length; cell++)
                    if (_parent[cell] != -1) yield return cell;
            }
        }

        /// <summary>Pontos dos pés do começo até a célula (inclusive).</summary>
        public List<Vector3> PathTo(int cell)
        {
            var path = new List<Vector3>();
            if (!IsReached(cell)) return path;
            while (true)
            {
                path.Add(_grid.FeetPosition(cell));
                if (_parent[cell] == cell) break;
                cell = _parent[cell];
            }
            path.Reverse();
            return path;
        }
    }
}
