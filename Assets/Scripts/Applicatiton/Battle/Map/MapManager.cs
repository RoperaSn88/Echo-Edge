using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using AndanteTribe.Utils.Unity;

using EchoEdge.Domain.Battle;
using EchoEdge.Domain.Map;
using EchoEdge.Domain.Phase;
using EchoEdge.Infra.Battle;
using EchoEdge.Infra.Map;
using EchoEdge.Presenter.Battle;

namespace EchoEdge.App.Battle
{
    public class MapManager: MonoBehaviour
    {
        public static MapManager Instance;

        /// <summary>
        /// マップの縦
        /// </summary>
        public const int MapHeight = 9;

        /// <summary>
        /// マップの横の既定値（CSV に横マス数が無いとき）。シーンの右壁・カメラもこの幅を基準に置いてある
        /// </summary>
        public const int DefaultMapWidth = 16;

        /// <summary>
        /// CSV で指定できる横マス数の下限
        /// </summary>
        public const int MinMapWidth = 8;

        /// <summary>
        /// CSV で指定できる横マス数の上限。シーンの床・奥と手前の壁はこの幅まで敷いておく
        /// </summary>
        public const int MaxMapWidth = 24;

        /// <summary>
        /// マップ全体
        /// </summary>
        private IUnit[,] _mapGrid = new IUnit[MapHeight, DefaultMapWidth];
        private readonly Dictionary<IUnit, (int h, int w)> _unitPositions = new();

        /// <summary>
        /// グリッドに登録せず盤面の外に立つユニット（『シーカー』など）。
        /// マスは占有しないが、ターンの行動は行う。
        /// </summary>
        private readonly List<IUnit> _offBoardUnits = new();

        /// <summary>
        /// 床ギミック（ワープホール・リエイムパッド）とトラップがあるマス。これらはマスを占有しない（敵は通過できる）が、
        /// エナジーウォールの設置・ビルダーの壁・シーカーの召喚はできない。
        /// </summary>
        private readonly HashSet<(int h, int w)> _floorGimmickCells = new();

        /// <summary>
        /// マップ配置のベースとなるオブジェクトのTransform
        /// </summary>
        [SerializeField]
        private Transform _baseTransform;

        /// <summary>
        /// マップ配置のベース座標を返す
        /// </summary>
        public Vector3 GetBasePos()
        {
            if (_baseTransform == null)
                throw new InvalidOperationException("MapManager: _baseTransform が設定されていません。インスペクターで割り当ててください。");
            return _baseTransform.position;
        }

        public int Height => MapHeight;

        /// <summary>
        /// マップの横。ウェーブの CSV を読み込むたびに変わる
        /// </summary>
        public int Width { get; private set; } = DefaultMapWidth;

        public void Start()
        {
            Instance = this;
        }

        public async UniTask BuildStageFromCsv()
        {
            // 幅を確定してから、盤面・右壁・カメラをその幅に合わせる
            Width = StageLayoutLoader.GetMapWidth(WaveManager.CurrentWaveCsv);
            ResetMap();
            ApplyWidthToStageFrame();
            BuildingManager.Instance?.ResetWalls();

            var clearCondition = StageLayoutLoader.GetClearCondition(WaveManager.CurrentWaveCsv);
            GameClearManager.SetStageClearConditionType(clearCondition.conditionType);

            var placements = StageLayoutLoader.GetPlacements(WaveManager.CurrentWaveCsv, MapHeight, Width);
            var initialEnemyCount = 0;
            await UniTask.WaitUntil(() => BuildingManager.Instance != null);
            await UniTask.WaitUntil(() => UnitSpawner.Instance != null);

            foreach (var placement in placements)
            {
                if (placement.objectKind == StageObjectKind.Wall)
                {
                    var buildingUnit = new building();
                    RegisterWall(buildingUnit, placement.height, placement.width);
                    BuildingManager.Instance.SetBuilding(placement.height, placement.width);
                    continue;
                }

                if (placement.objectKind == StageObjectKind.SlopeWall)
                {
                    var buildingUnit = new building();
                    RegisterWall(buildingUnit, placement.height, placement.width);
                    BuildingManager.Instance.SetSlopeWall(placement.height, placement.width, placement.slopeDirection);
                    continue;
                }

                if (placement.objectKind.IsFloorGimmick() || placement.objectKind == StageObjectKind.Trap)
                {
                    _floorGimmickCells.Add((placement.height, placement.width));
                    continue;
                }

                if (placement.objectKind == StageObjectKind.Unit)
                {
                    // 倒す対象ではないエネミー（『シーカー』など）は全滅条件の敵数に数えない
                    if (placement.enemyKind.IsDefeatTarget()) initialEnemyCount++;
                    // マスの占有登録はコンストラクタ内（LoadStatus完了前）に行われるため、
                    // サイズはあらかじめCSVから取得しておく（2x2など複数マスを占有するエネミー対応）。
                    var size = await EnemyStatusLoader.TryLoadSize((int)placement.enemyKind);
                    var unit = UnitFactory.Create(placement.enemyKind, placement.height, placement.width, size);
                    await unit.LoadStatus(placement.enemyKind, placement.level);
                    unit.SetScriptedActions(placement.actions);
                    UnitSpawner.Instance.SpawnView(unit, placement.enemyKind);
                }
            }

            // 床ギミック（ワープホール・リエイムパッド）の見た目と当たり判定を置く
            if (FloorGimmickManager.Instance != null)
            {
                FloorGimmickManager.Instance.Build(placements.Where(p => p.objectKind.IsFloorGimmick()), GetBasePos());
            }
            else if (placements.Any(p => p.objectKind.IsFloorGimmick()))
            {
                Debug.LogWarning("FloorGimmickManager がシーンに配置されていないため、床ギミック（ワープホール・リエイムパッド）を置けません");
            }

            // トラップの本体・見た目・当たり判定を置く
            if (TrapManager.Instance != null)
            {
                TrapManager.Instance.Build(placements.Where(p => p.objectKind == StageObjectKind.Trap), GetBasePos());
            }
            else if (placements.Any(p => p.objectKind == StageObjectKind.Trap))
            {
                Debug.LogWarning("TrapManager がシーンに配置されていないため、トラップを置けません");
            }

            // 敵撃破数以外の値（耐久ターン数、連続撃破数、ボスの敵ID）を必要とする条件はCSVの値を使う
            var needsConditionValueFromCsv = clearCondition.conditionType == StageClearConditionType.Endurance
                || clearCondition.conditionType == StageClearConditionType.DefeatInARow
                || clearCondition.conditionType == StageClearConditionType.DefeatBoss;
            GameClearManager.Initialize(needsConditionValueFromCsv ? clearCondition.conditionValue : initialEnemyCount);
        }

        /// <summary>
        /// 右壁とカメラを今の横マス数に合わせる
        /// </summary>
        private void ApplyWidthToStageFrame()
        {
            if (StageFrameView.Instance != null)
            {
                StageFrameView.Instance.Apply(Width);
            }
            else if (Width != DefaultMapWidth)
            {
                Debug.LogWarning($"StageFrameView がシーンに配置されていないため、右壁とカメラを横 {Width} マスに合わせられません");
            }
        }

        private void RegisterWall(IUnit wall, int h, int w)
        {
            if (_mapGrid[h, w] == null)
                _mapGrid[h, w] = wall;
            else throw new InvalidOperationException("指定したマスにはunitがいるか、範囲外です h:" + h + ", w:" + w);
        }

        public void RegisterUnit(IUnit unit, int h, int w)
        {
            var span = unit.GetSize().FootprintSpan();
            if (!IsFootprintFree(h, w, span, null))
            {
                throw new InvalidOperationException("指定したマスにはunitがいるか、範囲外です h:" + h + ", w:" + w);
            }

            SetFootprint(h, w, span, unit);
            _unitPositions[unit] = (h, w);
        }

        /// <summary>
        /// 指定した位置を左上として、size マス四方（2x2など）がすべて範囲内かつ空きマスか判定する。
        /// ignoreUnit を指定すると、そのユニット自身が占有しているマスは空きとして扱う（自己参照による移動判定用）。
        /// </summary>
        /// <summary>
        /// 盤面の外に立つユニットを登録する。グリッドのマスは占有しない。
        /// </summary>
        public void RegisterOffBoardUnit(IUnit unit)
        {
            if (unit == null || _offBoardUnits.Contains(unit)) return;
            _offBoardUnits.Add(unit);
        }

        public bool IsFootprintFree(int anchorH, int anchorW, int size, IUnit ignoreUnit)
        {
            for (var dh = 0; dh < size; dh++)
            {
                for (var dw = 0; dw < size; dw++)
                {
                    var h = anchorH + dh;
                    var w = anchorW + dw;
                    if (!IsInBounds(h, w)) return false;

                    var occupant = _mapGrid[h, w];
                    if (occupant != null && !ReferenceEquals(occupant, ignoreUnit)) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 指定座標のユニットを取得します。範囲外なら null を返します。
        /// </summary>
        /// <param name="h">高さ</param>
        /// <param name="w">横</param>
        /// <returns></returns>
        public IUnit GetUnitAt(int h, int w)
        {
            if (h < 0 || h >= MapHeight || w < 0 || w >= Width)
            {
                return null;
            }
            return _mapGrid[h, w];
        }

        /// <summary>
        /// 指定マスに床ギミック（ワープホール・リエイムパッド）かトラップがあるかどうか。
        /// これらのマスには、エナジーウォール・ビルダーの壁・シーカーの召喚を置かない。
        /// </summary>
        public bool HasFloorGimmickAt(int h, int w)
        {
            return _floorGimmickCells.Contains((h, w));
        }

        public bool IsInBounds(int h, int w)
        {
            return h >= 0 && h < MapHeight && w >= 0 && w < Width;
        }

        /// <summary>
        /// 移動先マス自身の重みを算出する。
        /// そのマスの前1マス（左方向）・上1マス・下1マスの3マスを見て、
        /// 壁が無いマスの個数分だけ重みを+1する（最大+3）。
        /// マップ範囲外は壁があるものとして扱う。
        /// </summary>
        private int GetCellWeight(int h, int w)
        {
            var weight = 0;
            if (!HasWall(h, w - 1)) weight++; // 前1マス（左方向）
            if (!HasWall(h - 1, w)) weight++; // 上1マス
            if (!HasWall(h + 1, w)) weight++; // 下1マス
            return weight;
        }

        /// <summary>
        /// 指定座標に壁（building）があるかどうかを判定する。範囲外は壁があるものとして扱う。
        /// </summary>
        private bool HasWall(int h, int w)
        {
            if (!IsInBounds(h, w)) return true;
            return _mapGrid[h, w] is building;
        }

        /// <summary>
        /// 指定座標のユニットを削除します（座標が有効なら null を代入）。
        /// </summary>
        public void RemoveUnitAt(int h, int w)
        {
            if (!IsInBounds(h, w)) return;
            var unit = _mapGrid[h, w];
            if (unit == null) return;

            // 2x2など複数マスを占有している場合があるため、登録済みのアンカー位置から占有マス全てを解放する
            var anchor = _unitPositions.TryGetValue(unit, out var pos) ? pos : (h, w);
            var span = unit.GetSize().FootprintSpan();

            for (var dh = 0; dh < span; dh++)
            {
                for (var dw = 0; dw < span; dw++)
                {
                    var ch = anchor.h + dh;
                    var cw = anchor.w + dw;
                    if (IsInBounds(ch, cw) && ReferenceEquals(_mapGrid[ch, cw], unit))
                    {
                        _mapGrid[ch, cw] = null;
                    }
                }
            }

            _unitPositions.Remove(unit);
        }

        /// <summary>
        /// 指定した座標にいるユニットに対して移動を行う。
        /// ユニットが
        /// </summary>
        public async UniTask<bool> TryMoveUnit(int count, int srcH, int srcW)
        {
            // 始点チェック
            if (!IsInBounds(srcH, srcW))
            {
                throw new NullReferenceException("始点がおかしいです。");
            }

            if (count <= 0) return true;

            // ユニットゲット
            var unit = _mapGrid[srcH, srcW];
            if(unit == null)
            {
                throw new NullReferenceException($"その位置にユニットはいません。h:{srcH}, w:{srcW}");
            }

            var mapSize = count * 2 + 1;
            var scoreMap = new byte[mapSize, mapSize];
            var steps = count;
            var minScore = int.MinValue / 4;
            var scoreByStep = new int[steps + 1, MapHeight, Width];
            var prevH = new int[steps + 1, MapHeight, Width];
            var prevW = new int[steps + 1, MapHeight, Width];
            var offset = Math.Max(0, Math.Min(byte.MaxValue, count));

            for (var step = 0; step <= steps; step++)
            {
                for (var h = 0; h < MapHeight; h++)
                {
                    for (var w = 0; w < Width; w++)
                    {
                        scoreByStep[step, h, w] = minScore;
                        prevH[step, h, w] = -1;
                        prevW[step, h, w] = -1;
                    }
                }
            }

            scoreByStep[0, srcH, srcW] = 0;

            var dirH = new[] { 0, -1, 1, 0 };
            var dirW = new[] { -1, 0, 0, 1 };
            var dirScore = new[] { 2, 1, 1, -1 };

            for (var step = 1; step <= steps; step++)
            {

                for (var h = 0; h < MapHeight; h++)
                {
                    for (var w = 0; w < Width; w++)
                    {
                        var baseScore = scoreByStep[step - 1, h, w];
                        if (baseScore == minScore) continue;

                        for (var dir = 0; dir < dirH.Length; dir++)
                        {
                            var nextH = h + dirH[dir];
                            var nextW = w + dirW[dir];
                            if (!IsInBounds(nextH, nextW)) continue;
                            if (_mapGrid[nextH, nextW] != null) continue;

                            var candidate = baseScore + dirScore[dir] + GetCellWeight(nextH, nextW);
                            if (candidate <= scoreByStep[step, nextH, nextW]) continue;

                            scoreByStep[step, nextH, nextW] = candidate;
                            prevH[step, nextH, nextW] = h;
                            prevW[step, nextH, nextW] = w;
                        }
                    }
                }
            }

            var hasDestination = false;
            var bestStep = -1;
            var dstH = srcH;
            var dstW = srcW;
            var bestScore = minScore;

            for (var step = 1; step <= steps; step++)
            {
                for (var h = 0; h < MapHeight; h++)
                {
                    for (var w = 0; w < Width; w++)
                    {
                        var score = scoreByStep[step, h, w];
                        if (score == minScore) continue;

                        var localH = h - srcH + count;
                        var localW = w - srcW + count;
                        if (localH >= 0 && localH < mapSize && localW >= 0 && localW < mapSize)
                        {
                            var stored = score + offset;
                            if (stored < 0) stored = 0;
                            if (stored > byte.MaxValue) stored = byte.MaxValue;
                            if (scoreMap[localH, localW] < stored) scoreMap[localH, localW] = (byte)stored;
                        }

                        if (!hasDestination || score > bestScore || (score == bestScore && (w < dstW || (w == dstW && Math.Abs(h - srcH) < Math.Abs(dstH - srcH)))))
                        {
                            hasDestination = true;
                            bestScore = score;
                            bestStep = step;
                            dstH = h;
                            dstW = w;
                        }
                    }
                }
            }

            if (!hasDestination) return true;

            var path = new List<(int h, int w)>();
            var currentH = dstH;
            var currentW = dstW;
            var currentStep = bestStep;

            while (currentStep > 0)
            {
                path.Add((currentH, currentW));
                var fromH = prevH[currentStep, currentH, currentW];
                var fromW = prevW[currentStep, currentH, currentW];
                if (fromH < 0 || fromW < 0) break;
                currentH = fromH;
                currentW = fromW;
                currentStep--;
            }

            path.Reverse();

            var moveFromH = srcH;
            var moveFromW = srcW;
            foreach (var waypoint in path)
            {
                _mapGrid[moveFromH, moveFromW] = null;
                _mapGrid[waypoint.h, waypoint.w] = unit;
                await unit.Move(waypoint.h, waypoint.w);
                moveFromH = waypoint.h;
                moveFromW = waypoint.w;
                _unitPositions[unit] = (moveFromH, moveFromW);
            }

            return true;
        }

        /// <summary>
        /// ユニットを指定位置に配置します（テストや初期配置用）。範囲外や既存ユニットがある場合は false。
        /// </summary>
        public bool PlaceUnitAt(IUnit unit, int h, int w)
        {
            if (unit == null) return false;
            var span = unit.GetSize().FootprintSpan();
            if (!IsFootprintFree(h, w, span, null)) return false;

            SetFootprint(h, w, span, unit);
            _unitPositions[unit] = (h, w);
            return true;
        }

        public async UniTask<bool> TryMoveUnitTo(IUnit unit, int dstH, int dstW)
        {
            if (unit == null) return false;
            if (!_unitPositions.TryGetValue(unit, out var src)) return false;

            var span = unit.GetSize().FootprintSpan();
            // 自身が現在占有しているマスは空きとして扱う（同じユニットが移動先にかぶっても問題ない）
            if (!IsFootprintFree(dstH, dstW, span, unit)) return false;

            SetFootprint(src.h, src.w, span, null);
            SetFootprint(dstH, dstW, span, unit);
            _unitPositions[unit] = (dstH, dstW);

            try
            {
                await unit.Move(dstH, dstW);
            }
            catch
            {
                SetFootprint(dstH, dstW, span, null);
                SetFootprint(src.h, src.w, span, unit);
                _unitPositions[unit] = src;
                return false;
            }

            return true;
        }

        /// <summary>
        /// anchorH/anchorW を左上として size マス四方に unit（null可）を書き込む
        /// </summary>
        private void SetFootprint(int anchorH, int anchorW, int size, IUnit unit)
        {
            for (var dh = 0; dh < size; dh++)
            {
                for (var dw = 0; dw < size; dw++)
                {
                    var h = anchorH + dh;
                    var w = anchorW + dw;
                    if (IsInBounds(h, w))
                    {
                        _mapGrid[h, w] = unit;
                    }
                }
            }
        }

        private List<IUnit> GetUnitsInMapOrderSnapshot()
        {
            return _unitPositions
                .OrderBy(pair => pair.Value.w)
                .ThenBy(pair => pair.Value.h)
                .Select(pair => pair.Key)
                .ToList();
        }

        public List<(IUnit unit, int h, int w)> GetUnitPositionsSnapshot()
        {
            return _unitPositions
                .Select(pair => (pair.Key, pair.Value.h, pair.Value.w))
                .ToList();
        }

        /// <summary>
        /// ユニットを行動させる
        /// </summary>
        [Button("動かす")]
        public async UniTask MoveUnit()
        {
            // 盤面外のユニット（『シーカー』、行動順は前）は盤面上のユニットより先に行動する
            foreach (var unit in _offBoardUnits.ToList())
            {
                if (_offBoardUnits.Contains(unit) && unit.CanMove())
                {
                    await unit.MoveTurn();
                }
            }

            // 盤面上のユニットの順番は、盤面外のユニットの行動が終わってから確定させる。
            // これにより『シーカー』が召喚した『エナー』も、召喚されたターンに動く。
            foreach (var unit in GetUnitsInMapOrderSnapshot())
            {
                if (_unitPositions.ContainsKey(unit) && unit.CanMove())
                {
                    await unit.MoveTurn();
                }
            }
        }

        public async UniTask ExecuteTurnStartActions()
        {
            foreach (var unit in _offBoardUnits.ToList())
            {
                await unit.OnTurnStart();
            }

            foreach (var unit in GetUnitsInMapOrderSnapshot())
            {
                if (_unitPositions.ContainsKey(unit))
                {
                    await unit.OnTurnStart();
                }
            }
        }

        public async UniTask ExecuteTurnEndActions()
        {
            foreach (var unit in _offBoardUnits.ToList())
            {
                await unit.OnTurnEnd();
            }

            foreach (var unit in GetUnitsInMapOrderSnapshot())
            {
                if (_unitPositions.ContainsKey(unit))
                {
                    await unit.OnTurnEnd();
                }
            }
        }

        /// <summary>
        /// マップ上の敵ユニットの数を返します。
        /// </summary>
        public int CountEnemies()
        {
            return _unitPositions.Count;
        }

        public void ResetMap()
        {
            _mapGrid = new IUnit[MapHeight, Width];
            _unitPositions.Clear();
            _floorGimmickCells.Clear();

            // 盤面外のユニットは倒されずに残るため、ウェーブの切り替え時に表示を片付ける
            foreach (var unit in _offBoardUnits)
            {
                if (unit is IOffBoardUnit offBoardUnit) offBoardUnit.Despawn();
            }
            _offBoardUnits.Clear();
        }
    }
}
