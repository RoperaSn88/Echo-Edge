# ステージ幅（横マス数）を CSV に合わせて可変にする — 実装仕様

ステージ（ウェーブ）CSV から盤面の横マス数を読み、盤面データ・壁・床・カメラ・ステージエディタをその幅に合わせる。
縦（9マス）は今回は固定のまま。

> 「決めること」の章に選択肢を並べています。本文は **おすすめ案（★）** で書いているので、別案にする場合はその部分だけ差し替えます。

---

## 1. 現状（main 4313e10 時点の調査結果）

### 盤面データ
- `MapManager.MapHeight = 9` / `MapManager.MapWidth = 16` が **const**。`_mapGrid = new IUnit[MapHeight, MapWidth]`。
- `MapManager.Height` / `Width` プロパティは const を返すだけ。
- const を直接使っている箇所
  - `MapManager.cs`: `_mapGrid` 初期化・`ResetMap`・`GetUnitAt`・`IsInBounds`・`BuildStageFromCsv`（`GetPlacements` に渡す）・経路探索の配列（`scoreByStep` など 266〜330行あたり）
  - `StageEditorWindow.cs`: `LoadCsv`・壁配列・占有配列・グリッド描画・`IsInBounds` など約10箇所
- プロパティ経由（幅が変わればそのまま追従する）
  - `EnemyMovePlanner`（`IEnemyMoveBoard.Width`）、`BaseUnit.MapManagerMoveBoard`、`StageMoveSimulator.GridMoveBoard`（配列サイズから取得）
  - `Seeker`（召喚先の走査）、`MagneticCore`（最大距離・最大マス数）、`MagneticCoreRangeView`（`IsInBounds`）

### CSV（`StageLayoutLoader`）
- 1行目: `クリア条件ID, 値`（`GetClearCondition`）
- 2行目: ヘッダー（読み飛ばし。エディタは保存時に書き戻す）
- 3行目〜: `ObjectKind, Height, Width, ...`。`GetPlacements(csv, mapHeight, mapWidth)` で範囲外の行は警告して捨てる。
- ウェーブごとに CSV が別（`StageWaveSet_{Level}.asset` の `WaveCsvList`）。`MapManager.BuildStageFromCsv()` は
  `StartPhase`（ウェーブ0）と `NextWavePhase`（ウェーブ切替）で毎回呼ばれる。

### ワールド座標
- マス (h, w) のワールド座標 = `EnemyBasePos`（`MapManager._baseTransform` / `UnitSpawner.unitsParent`, ワールド (-7.5, 0.75, -5.5)）+ `(w, 0, h)`。1マス = 1unit。
  - 16マスのとき盤面は x = -7.5〜7.5、z = -5.5〜2.5。**左端（w=0）が城壁側、敵は w を減らす方向に進む**。
- プレイヤーは x = -8（盤面の左外）。各 `*AttackAction` の帰還位置も `new Vector3(-8, …)` 固定。
- `PlayerEquipPhase.GetFloorPos` は床へのレイキャスト結果から basePos を引いてマスを求める（幅に依存しない）。

### 床・外周の壁（MainGame.unity の `Grid`、GameObject ブラシで手置き）
| Tilemap (y) | 中身 | x 範囲 | 役割 |
|---|---|---|---|
| `Tilemap` (0) | stone | -15.5〜17.5（z -5.5〜3.5） | 床。盤面より広く敷いてある |
| `Tilemap` (0) | brick | z -6.5 の行ほか | 手前の縁 |
| `Tilemap (1)` | brick | z = 3.5 の行（-15.5〜17.5） | **奥の壁**（反射する） |
| `Tilemap (1)` | barrier | z = -6.5 の行（-14.5〜14.5） | **手前の見えない壁** |
| `Tilemap (1)` | barrier | x = -9.5 の列（z -5.5〜2.5） | **左（プレイヤー背後）の見えない壁** |
| `Tilemap (1)` | brick | **x = 8.5 の列（z -5.5〜2.5）** | **右端の壁（一閃の「最奥」）** |
| `Tilemap (2)`〜`(5)`, `(-1)`, `(-2)` | brick | — | 奥の壁の2段目・装飾 |
- brick / barrier は Layer `Wall`（`PlayerController._layerMask` の反射対象）。一閃・予測線はこれへのレイキャストで止まる/反射するので、**右壁を動かせば一閃の到達点も自動で変わる**。
- `Grid (1)` は y = -1 の背景装飾。

### カメラ（`CameraManager`）
- 盤面全体を映す基準点 `_defaultCameraPos` = `CameraThing`（ワールド (0, 0, -2.5)）。`Start()` → `Initialize()` で `_baseCameraPos` に保存し、`ActResetCameraTarget` などで戻る。
- 距離は const: `DefaultCameraDistance = 13`、真上視点 `TopCameraDistance = 9`。`CalculateFramingDistance` は最大を `DefaultCameraDistance` でクランプ。
- vcam の FOV 60、真上視点は Orthographic（`OrthographicSize = 5`、コードからは変えていない）。
  16:9 だと横に見えるのは 2×5×16/9 ≒ 17.8 unit で、16マス＋左右の壁（18 unit）でほぼいっぱい。

### その他の固定位置
- `UnitSpawner.seekerStandPoint` = `OutEnemyStandPoint`（ワールド (4.5, 1.76, -8.5)、盤面の手前外）。足場の brick も `Tilemap (1)` に手置き。
- `FloorGimmickManager` がシーンにあるが、コードは main 未マージ（ワープホール PR #306）。

---

## 2. 仕様（おすすめ案）

### 2-1. CSV フォーマット ★案A: 1行目の3列目に横マス数
```
1, 0, 20
ObjectKind,Height,Width,EnemyKind,Level,Actions
Unit, 4, 18, Enar
...
```
- 1行目 = `クリア条件ID, 値, 横マス数`。
- 3列目が無い・空・数値でない → **16（従来値）**。既存 CSV はそのまま動く。
- 範囲は `MinMapWidth`〜`MaxMapWidth`（★ 8〜24。2-4 参照）。範囲外は警告を出してクランプ。
- ウェーブごとに別の幅にしてよい（ウェーブ切替時に盤面を作り直す。2-5 参照）。

### 2-2. 盤面データ（`MapManager`）
- `public const int MapWidth = 16;` を削除し、以下に置き換える。
  ```csharp
  public const int MapHeight = 9;
  public const int DefaultMapWidth = 16;
  public const int MinMapWidth = 8;
  public const int MaxMapWidth = 24;
  public int Height => MapHeight;
  public int Width { get; private set; } = DefaultMapWidth;
  ```
- `BuildStageFromCsv()` の先頭で幅を確定してから盤面を作る。
  ```csharp
  Width = StageLayoutLoader.GetMapWidth(WaveManager.CurrentWaveCsv); // 範囲チェック込み
  ResetMap();                    // new IUnit[MapHeight, Width]
  StageFrameView.Instance?.Apply(Width);   // 壁・床・カメラの更新（2-3, 2-4）
  ...
  var placements = StageLayoutLoader.GetPlacements(csv, MapHeight, Width);
  ```
- `MapManager` 内の `MapWidth` 参照（`GetUnitAt`・`IsInBounds`・経路探索の配列など）はすべて `Width` に置換。
- 他クラスで `MapManager.MapWidth` を直接使っている所は無い（エディタを除く）。`MapManager.Instance.Width` 経由の箇所はそのまま。

### 2-3. 見た目 ★案(i): 右壁だけ動かす（床・奥/手前の壁は最大幅ぶん敷いておく）
- 盤面は **左端固定で右に伸びる**（★。プレイヤー位置 x=-8・帰還位置・左の barrier・城壁側の見た目は変えない）。
- **シーン作業**（ロペさん。手順は 4章）
  1. `Tilemap (1)` の x = 8.5 列の brick（z -5.5〜2.5 の9個）を `Grid` の外の新規 GameObject `RightWall` の子に移す。
     見た目の位置は今と同じまま（= 横幅 16 の位置）にしておく。`RightWall` 自体の位置はどこでもよい（子ごと差分で動かすため）。
  2. 床（`Tilemap` の stone）と、奥の壁（`Tilemap (1)(2)` の z=3.5 行）、手前の barrier（`Tilemap (1)` の z=-6.5 行）、手前の縁（`Tilemap` の z=-6.5 brick）を、
     **最大幅のときの右壁（x = -7.5 + 24 = 16.5）の1マス右（x = 17.5）まで**敷く。
     - 床と奥の壁はすでに 17.5 まであるので、主に手前の barrier 行（現在 14.5 まで）を 15.5〜17.5 に足す。
- **新規 `StageFrameView`**（`Assets/Scripts/Presenteation/Battle/StageFrameView.cs`、シーンに1つ）
  - 右壁を入れる Transform の変数を用意する。
    ```csharp
    /// <summary>右端の壁（横幅 16 のときの位置に置いておく）</summary>
    [SerializeField] private Transform _rightWall;
    private Vector3 _rightWallBasePosition;   // Awake で _rightWall.position を保存
    ```
  - **基準はシーンに置いた今の位置 = 横幅 16 のときの位置**。座標を計算で決めず、置いた位置からの差分だけ動かす。
  - `Apply(int width)`:
    ```csharp
    var offset = width - MapManager.DefaultMapWidth;            // 16 なら 0
    _rightWall.position = _rightWallBasePosition + Vector3.right * offset;
    ```
    - 幅 16 のときは基準位置のまま（何もしないのと同じ）。16 以外のときだけ x が (width - 16) マスずれる（1マス = 1unit）。例: 20 → +4、12 → -4。
    - ウェーブで 20 → 16 に戻ったときも基準位置へ戻る（毎回「基準＋差分」で置くため、ずれが積み重ならない）。
    - `_rightWall` が未設定なら警告ログだけ出して動かさない。
    - 動かしたあと `Physics.SyncTransforms()` を呼び、同じフレーム内の予測線レイキャストにも反映させる。
  - 右壁より右の床は「場外」として見えたままになる（現状も 8.5〜17.5 に床が見えているので同じ見た目）。
- 右壁より右のマスはクリックしても `IsInBounds` で弾かれるので、装備の置き先にはならない（現状どおり）。

### 2-4. カメラ（常にステージ全体を映す）
**方針**: 今の横幅 16 のときのカメラ位置と OrthographicSize を「デフォルト」として保存し、幅が変わるたびに **デフォルト＋差分** で置き直す（右壁と同じ考え方）。
今の画面の余白（16マスのときに盤面の左右に見えている量）がそのまま保たれる。

#### 位置
- 盤面は左端固定で右に (width − 16) マス伸びるので、盤面の中心は (width − 16) / 2 だけ右へ動く。
  ```csharp
  cameraPos = _defaultCameraBasePos + Vector3.right * ((width - 16) * 0.5f);
  ```
- `_defaultCameraBasePos` は `Initialize()` で保存している今の `_baseCameraPos`（`CameraThing` の位置）。`ActResetCameraTarget` などで戻る先（`_baseCameraPos`）をこの値で上書きする。

#### OrthographicSize の式
直交投影で画面に映る範囲は
- 縦 = `2 × size`
- 横 = `2 × size × aspect`（aspect = 画面の横 / 縦。16:9 なら 1.777…）

で、カメラの距離には関係しない。横幅が (width − 16) マス = (width − 16) unit 増えたとき、**横に映る範囲を同じだけ増やせば左右の余白は16マスのときと変わらない**。
横の範囲を ΔW 増やすには size を ΔW / (2 × aspect) 増やせばよいので、

```
size(width) = max( size16 , size16 + (width − 16) / (2 × aspect) )
```

- `size16` = 横幅 16 のときの OrthographicSize（今の値。シーンの vcam は 5）。
- 例（16:9、size16 = 5）: 20マス → 5 + 4/3.56 ≒ **6.13**、24マス → ≒ **7.25**、16マス → 5。
- **16 未満では size16 のまま**にする（`max`）。縦の 9 マスは幅に関係なく固定なので、size を小さくすると上下が切れるため。狭いステージは左右の余白が広がるだけ。
- aspect は `Camera.main.aspect` を使う。ウィンドウサイズが変わる環境（unityroom など）では、aspect が変わったときにも同じ式で計算し直す（`LateUpdate` で前回の aspect と比べる程度でよい）。
- 「余白も幅に比例させたい」場合は代わりに `size16 × width / 16` もあるが、縦の余白まで増えて盤面が小さく見えるので、上の差分式をおすすめ。

```csharp
private float CalcOrthographicSize(int width, float aspect)
{
    var size = _defaultOrthographicSize + (width - MapManager.DefaultMapWidth) / (2f * aspect);
    return Mathf.Max(_defaultOrthographicSize, size);
}
```

#### 透視投影（FOV 60）の通常視点で使う場合
今の通常視点は透視投影（距離 13）、真上視点だけ Orthographic になっている。通常視点も同じ考え方で、盤面の位置で横に見える幅 `2 × d × tan(FOV/2) × aspect` を (width − 16) 増やすには

```
distance(width) = max( d16 , d16 + (width − 16) / (2 × tan(FOV/2) × aspect) )
```
（d16 = 13。16:9 なら 20マスで ≒ 14.95、24マスで ≒ 16.9）。カメラを 10° 傾けているぶん厳密ではないが、差は小さいので実機で余白を見て調整する。

#### CameraManager の変更
- `Initialize()` で `_defaultCameraBasePos`（= 今の `_baseCameraPos`）と `_defaultOrthographicSize`（= vcam の `Lens.OrthographicSize`）を保存する。
- `ApplyStageWidth(int width)` を追加し、`StageFrameView.Apply` から呼ぶ。
  - `_baseCameraPos` を「位置」の式で更新。カメラが通常位置にいる（移動中・追尾中でない）なら `_defaultCameraPos.position` も即座に合わせる。ウェーブ切替時は `NextWavePhase` の `ActResetCameraTarget()` で新しい位置へ戻る。
  - `_cinemachineCamera.Lens.OrthographicSize` を上の式で更新。
  - 通常視点が透視投影のままなら、const `DefaultCameraDistance` をフィールドにして距離の式で更新し、`ResetCameraTarget`・`ActMoveCameraToDefault` と `CalculateFramingDistance` のクランプ上限をこのフィールドに置換。
- 攻撃時のズームや敵の攻撃カメラなど一時的に寄る演出はそのまま。戻る先（基準位置・サイズ）だけが幅に合う。

### 2-5. ウェーブ切替で幅が変わるとき
- `NextWavePhase` は `ShowNextWave()` と `BuildStageFromCsv()` を並行で走らせているので、ウェーブ演出中に右壁が移動・カメラ基準点が変わる。
  右壁はまず **瞬間移動**（★）。気になるなら `StageFrameView` で DOTween の移動にする（壁の出現演出 `EnergyWallEffectView` と同様の沈む→生える演出も可）。
- 前ウェーブの敵は全滅しているはずなので、盤面を作り直しても残るユニットは無い（盤面外のシーカーは `ResetMap` で片付け済み）。

### 2-6. 盤面の外に立つもの
- `seekerStandPoint`（シーカーの立ち位置）は盤面の手前外に固定。幅を変えても x=4.5 のまま（★）。
  右に寄せたい場合は `StageFrameView` で `x = basePos.x + width * 0.75` のように動かす（足場の brick も一緒に `RightWall` と同じく別オブジェクト化が必要）。

### 2-7. ステージエディタ（Tools > Stage > Stage Editor）
- `LoadCsv`: `StageLayoutLoader.GetMapWidth(csv)` で `_width` を持ち、`GetPlacements(csv, MapManager.MapHeight, _width)`。
- `MapManager.MapWidth` の参照（壁配列・占有配列・グリッド描画・`IsInBounds` など）をすべて `_width` に置換。`StageMoveSimulator` は配列サイズから幅を取るので変更不要。
- クリア条件欄の下に「横マス数」の `IntSlider(MinMapWidth, MaxMapWidth)` を追加。
  - 幅を縮めて範囲外になる配置があるときは保存前に HelpBox で警告し、保存時はその行を捨てる（`GetPlacements` と同じ扱い）。
- 保存: 1行目を `{(int)type}, {value}, {width}` で書く。**幅が 16 でも3列目を書く**（★。どの CSV も見れば幅が分かるように）。
  - 今は `_conditionLine` を読み込んだ文字列のまま書き戻しているので、幅を変えたときも `_conditionLine` を組み立て直す。

### 2-8. 変更しないもの（幅に追従済み）
- `EnemyMovePlanner` / `StageMoveSimulator`（`IEnemyMoveBoard.Width`）
- `Seeker`・`MagneticCore`・`MagneticCoreRangeView`・Pusher（`IsInBounds` / `Width`）
- 一閃（各 `*AttackAction`）・予測線 `PlayerAttackGuideLine`（壁レイキャスト）
- `BaseUnitView` / `BuildingView` / `UnitSpawner.GetCellWorldPosition`（`EnemyBasePos` 基準のローカル座標）
- ワープホール（#306）がマージされたら、`FloorGimmickManager` の配列確保を `MapManager.Instance.Width` 基準にすること。

---

## 3. 決めること

| # | 論点 | 案 | メモ |
|---|---|---|---|
| 1 | 幅を CSV のどこに書くか | **★A. 1行目の3列目**（`1, 0, 20`） | 後方互換。エディタの書き戻しも1行目だけで済む |
| | | B. 専用の行を追加（例: 1行目 `MapWidth, 20`、クリア条件を2行目へ） | 読みやすいが既存 CSV 全部の行がずれる。`PlacementStartLine` も変更 |
| | | C. 書かずに「配置の最大 w + 1」から推定 | CSV 変更ゼロだが、右側を空けたステージが作れない |
| | | D. CSV ではなく `StageWaveSetData`（ステージ単位）に持つ | ご要望の「CSV から取得」から外れる |
| 2 | 見た目の作り方 | **★(i) 右壁だけ動かす**（床・奥/手前の壁は最大幅ぶん手置き） | シーンの手作り装飾をそのまま使える。最大幅に上限がつく |
| | | (ii) 床・外周の壁を実行時に prefab から生成 | 幅の上限なし。今の Tilemap の床・壁を消して作り直しが必要、装飾は別管理 |
| 3 | どちらに伸ばすか | **★左端固定で右に伸ばす** | プレイヤー・帰還位置（x=-8）・左の barrier は変更なし |
| | | 中央固定で左右に伸ばす | 見た目の中心は保てるが、プレイヤー位置・帰還位置・左壁も動かす必要あり |
| 4 | 幅の範囲 | **★8〜24** | 24 は 2-3 の床の敷き足しとカメラで決まる上限。実機で調整 |
| 5 | ウェーブごとに幅を変えてよいか | **★変えてよい**（右壁は瞬間移動） | 「ステージ単位で1ウェーブ目の幅を使う」にすることも可 |

---

## 4. Unity 側の作業（ロペさん）

実装 PR のマージ後に行う想定。

1. **右壁の分離**: `Grid/Tilemap (1)` の x = 8.5、z = -5.5〜2.5 の brick 9個を、`Grid` の外に作った `RightWall`（空の GameObject）の子へ移す。
   Tile Palette で消して `RightWall` の下に brick.prefab を置き直す方が確実（Tilemap の子のままだとパレット操作で消える可能性があるため）。
2. **最大幅ぶんの敷き足し**: 手前の barrier 行（`Tilemap (1)`、z = -6.5）を x = 17.5 まで、手前の縁（`Tilemap`、z = -6.5 brick）も同様に。床と奥の壁が 17.5 まであることを確認。
3. MainGame に `StageFrameView` を置き、`Right Wall` に `RightWall` を割り当てる（未設定なら右壁は動かさず警告ログ）。`RightWall` は横幅 16 の位置に置いたままにする。
4. 確認
   - 既存ステージ（3列目なし）が今までどおり 16 マスで遊べる。
   - CSV 1行目を `1, 0, 24` にしたウェーブで、右壁が今の位置から +8（x = 16.5）に来る／一閃が右壁で反射する／敵が w=23 から歩いてくる／通常・真上視点で盤面全体が映る。
   - `1, 0, 8` でも同様（カメラ距離は 13 のまま、右壁が今の位置から -8（x = 0.5）に来る）。
   - ウェーブ間で幅が変わるステージで、切替後に壁・カメラが新しい幅に合っている。
   - ステージエディタで幅を変えて保存 → 1行目に3列目が書かれる、範囲外の配置に警告が出る。
