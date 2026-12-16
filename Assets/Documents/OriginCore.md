# 源核（OriginCore）とモジュール

Notion「2. モジュール」「2.1. モジュール一覧」の源核とモジュールを、ドメイン層とアプリケーション層で定義したもの。
モジュールの種類・数値はまだ決まっていないので、種類はマスターデータ（ScriptableObject）で後から足せるようにしている。

このPRでは **画面（Presenter・シーン）と、戦闘ステータスへの反映はまだつないでいない**。

## 用語

| 日本語 | コード |
| --- | --- |
| 源核 | `OriginCoreBoard`（盤面とルール）、`OriginCoreState`（所持モジュール＋配置） |
| モジュール（種類ごとのマスターデータ） | `ModuleDefinition` / `ModuleDefinitionAsset` |
| 所持しているモジュール1個 | `OwnedModule`（個体IDで区別。同じモジュールを複数持てる） |
| 源核の画面 | `OriginCoreScreen` |

## クラス

### Domain（`Assets/Scripts/Domain/OriginCore`、`EchoEdge.Domain.OriginCore`）

- `CoreCell`：源核のマス座標。X=列（左が0）、Y=行（上が0）。
- `ModuleShape`：1〜8マスの、上下左右に連結した形。左上 (0,0) に正規化し、4方向の回転を前計算する。裏返しはなし。`GetPivot` は形の中心に一番近いマスで、カーソルの下にこのマスが来るように置く。
- `ModuleDefinition`：ID・名前・種類（Kind）・系統・大きさ・形・効果・「1つまで」かどうか。
  - `Kind`：隣接による増幅と「1つまで」の判定に使う。同じ種類の大・中・小には同じ値を入れる。
- `ModuleStatKind`：効果で上がるステータス。仮の項目も含む。数値で保存されるので、新しい値は末尾に足すこと。
- `OriginCoreBoard`：既定は横8×縦5。はみ出し・重なり・「1つまで」を判定する（`PlacementResult`）。`GetSameKindEdges` は、同じ種類のモジュールのつなぎ目を光らせる表示に使う。
- `OriginCoreBonus`：置いているモジュールの効果の合計。
  - 隣接による増幅は `IAdjacencyBonusRule` で差し替える（未定なので、既定は増幅なしの `NoAdjacencyBonusRule`）。
  - 特殊系（1つまで）は増幅しない。

### Application（`Assets/Scripts/Applicatiton/OriginCore`、`EchoEdge.App.OriginCore`）

- `OriginCoreState`：
  - セーブデータの読み込みと保存（`Load` / `Save`）。
  - 報酬の付与（`Grant`。NEW 付きで所持一覧に足して保存する）。
  - NEW 表示の管理と、効果の合計。
- `OriginCoreManager`：シーンをまたいで `OriginCoreState` を持つ static の入口。
  - 起動時に `Initialize(master, repository)` を呼ぶ。
  - `ShouldOpenScreenAfterStageClear(hasNextStage)` は、クリア後の「続ける」で源核の画面を出すかどうかを返す。新しいモジュールがあり、次のステージがあるときだけ true。
- `OriginCoreScreen`：源核の画面の操作。見た目は持たない。

| 入力 | 呼ぶメソッド |
| --- | --- |
| 左クリック（一覧） | `Grab(instanceId)` |
| 左クリック（源核上、何も掴んでいない） | `GrabAt(cell)` |
| 左クリック（源核上、掴んでいる） | `TryPlaceHeld(cell)` |
| ホイール | `RotateHeld()` |
| 右クリック（掴んでいる） | `ReturnHeld()` |
| 右クリック（源核上） | `RemoveAt(cell)` |
| カーソル移動 | `GetPreview(cell)`：置くマスと置けるかどうか（置けなければ赤く表示）<br>`CalculatePreviewBonus(cell)`：「配置後」の効果 |
| 「すべて外す」 | `RemoveAll()` |
| 「決定」 | `Confirm()`：NEW を消して保存し、`Confirmed(mode)` を呼ぶ |

  - 「現在」の効果は `BonusAtOpen`（画面を開いたとき）。
  - 一覧の並びは `ModulesForList`（NEW が先頭）。暗く表示するかどうかは `IsBlocked`、「配置中」の表示は `IsPlaced` で判定する。
  - 配置は変わるたびに自動で保存する。

### Infrastructure（`Assets/Scripts/Infrastructure/OriginCore`、`EchoEdge.Infra.OriginCore`）

- `ModuleDefinitionAsset`：モジュール1種類分のマスターデータ。
- `ModuleMasterDataAsset`：一覧で、`IModuleMasterRepository` を実装する。
- `OriginCoreSaveManager`：PlayerPrefs（キー `OriginCore.SaveData`）に JSON で保存する。
  - 設定リセット（`EventResetService`）で消して、読み直すようにした。

## マスターデータの作り方

1. Project ビューで Create > EchoEdge > OriginCore > Module Definition を選び、モジュールを1種類ずつ作る。
   - ID はセーブデータに残るので、決めたら変えない。
   - Cells は形のマスで、X が右、Y が下。例：L字の3マスは (0,0) (0,1) (1,1)。
2. Create > EchoEdge > OriginCore > Module Master Data を作り、Modules に 1. のアセットを登録する。
3. 起動時に `OriginCoreManager.Initialize(masterDataAsset, new OriginCoreSaveManager())` を呼ぶ（呼ぶ場所は画面をつなぐときに決める）。

## まだやっていないこと

- 源核の画面の Presenter・シーン・UI。レイアウトは Figma「源核（ステージクリア後）」のとおり。
  - 上：横スクロールの所持一覧
  - 左：源核
  - 右上：効果一覧
  - 右下：決定
- ステージクリア報酬・サブクエスト報酬から `Grant` を呼ぶ処理。
- `OriginCoreManager.CurrentBonus` を戦闘のステータス（`PlayerStatusRegistar` など）に反映する処理。
- 石による強化（`EnhancementManager`）の廃止。
- 大きさごとのマス数の制限、隣接による増幅の具体的なルール。どちらも仕様が未定。
