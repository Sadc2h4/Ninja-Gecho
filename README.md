# Ninja_Gecho
<!-- .NET 8 / Windows x64 -->
![.NET](https://img.shields.io/badge/language-.NET%208-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D4?style=flat-square&logo=windows&logoColor=white)
![Architecture](https://img.shields.io/badge/arch-x64-gray?style=flat-square)

<img width="730" height="525" alt="MainConsoleBG" src="https://github.com/user-attachments/assets/4319c047-d691-429d-8ebe-1e44d76801ea" />


## 概要

Ninja_Gecho is a lightweight Windows tool for making image backgrounds transparent.  
画像を開いて,クリック操作で背景や指定範囲を透過 PNG として保存できます.
本アプリケーションは画像の背景や指定した場所を手軽に透過して保存するために作成されました.
画像の透過以外にも解像度を維持したサイズ変更するなど,手作業だと調整が大変な作業も簡単に実施できるようにしています.

## ダウンロード

<a href="https://github.com/Sadc2h4/Ninja-Gecho/releases/tag/v1.6">
  <img
    src="https://raw.githubusercontent.com/Sadc2h4/brand-assets/main/button/Download_Button_1.png"
    alt="Download .zip"
    height="48"
  />
</a>

## Features / 主な機能

| Feature | Description |
|--------|-------------|
| 塗りつぶしモード / Bucket | クリックした点と同じ色がつながっている範囲を透過します. |
| 主線保護塗りつぶし / Protected Bucket | Broken line art の線抜けを保護し,内側への透過漏れを軽減します. |
| 色選択モード / Color Select | クリックした色に近いピクセルを画像全体から透過します. |
| 四角形モード / Rectangle | 範囲を置いてから右クリックで,透過 / 不透明に戻す / 切り抜き / 画像として保存 / コピーを選べます. |
| 消しゴムモード / Eraser | 四角または丸の eraser で部分的に透過します.サイズは 1〜200 pixel で,`表示 > 消しゴム設定` から変更できます. |
| フィニッシュ / Finish | 透明部分のふちに残った半端な色をなじませます. |
| 現在の拡大率で保存 / Save Current Zoom | 25%, 50%, 200%, 400% など,表示倍率に合わせて pixel-perfect resized PNG を保存します. |
| 対応形式 / Input formats | PNG, JPEG(JFIF), BMP, GIF, TIFF, WebP を読み込めます. |
| 画像変換 / Image conversion | メニューの『画像変換』を押してからドロップすると,対応画像を PNG / JPEG / BMP に一括変換します. |
| 移動モード / Pan | 拡大時にマウスホイール押し込みドラッグ,または移動モードボタンを押して左ドラッグすると表示位置を移動できます.もう一度押すと直前のモードへ戻ります. |
| コマンドライン / CLI | GUIを開かずに透過,拡張子変換,拡大縮小,切り抜き,画像情報取得を実行できます.JSON出力にも対応しています. |

## Latest Changes / v1.6

- 四角形モードはドラッグで範囲を置き,右クリックから透過 / 不透明に戻す / 切り抜き / 画像として保存 / コピーを選ぶ方式になりました.切り抜きは Undo に対応し,Delete で透過,Esc で選択解除できます.
- `表示 > 消しゴム設定` で四角 / 丸とサイズ 1〜200 pixel を選べる設定バーを追加しました.マウス位置にプレビュー枠を表示し,速いドラッグでも途切れずに塗れます.
- CLI に `crop` を追加しました.`--rect x,y,w,h` で指定した範囲を PNG に切り抜き,JSON 出力にも対応します.

## Setup

特別なインストールは不要です.  
Place `Ninja_Gecho.exe` in any folder and run it.

```text
Ninja_Gecho.exe
```

## Usage / 使い方

1. `ファイル > 開く` から画像を開きます. PNG, JPEG(JFIF), BMP, GIF, TIFF, WebP に対応しています.
2. ツールバーから透過モードを選び,画像上をクリックします.
3. `誤差許容度(0-255)` で同色判定の幅を調整します.
4. `不透明度(0-255)` で透過後の alpha を指定します.完全透過は `0` です.
5. `ファイル > 名前を付けて保存` で通常 PNG 保存します.
6. `ファイル > 現在の拡大率で保存` で,表示倍率のサイズにピクセルを保ったままリサイズして PNG 保存します.
7. 画像をウィンドウへドラッグ&ドロップすると編集用に開きます.複数ファイルの場合は最初の対応画像を開きます.
8. メニューバーの `画像変換` を押してから画像やフォルダをスクリーンへドロップすると,PNG / JPEG / BMP に一括変換できます.変換結果は `変換後_形式名` フォルダに保存します.スクリーンは変換完了または右上の × ボタンで解除されます.
9. `四角形モード` で左ドラッグして範囲を置き,右クリックから透過 / 不透明に戻す / 切り抜き / 画像として保存 / コピーを選びます.保存とコピー後は選択を保持します.キャンバスにフォーカスがあるときは Delete で透過,Esc で解除できます.
10. `表示 > 消しゴム設定` で設定バーを表示し,四角 / 丸とサイズ 1〜200 pixel を選びます.数値入力とスライダーは連動し,メインのツールバーとは独立して表示 / 非表示にできます.消しゴムを Shift を押しながら使うと不透明(255)へ戻せます.

Ctrl+ホイールでカーソル位置を基準にズームし,ホイールで縦スクロール,Shift+ホイールで横スクロールできます.
拡大時はマウスホイール押し込みドラッグ,または `移動モード` の左ドラッグで表示位置を移動します.

## Command Line / コマンドライン

Run commands without opening the GUI.引数なしではGUIを開き,既存の対応画像パスを1つ渡した場合もGUIでその画像を開きます.
入力には相対パスと絶対パスが使えます.空白を含むパスは引用符で囲みます.バージョンは `--version`,詳しい使い方は `--help` (`-h`, `/?`, `help` も可)で表示します.

| Command | Description |
|---------|-------------|
| `convert <入力...> --format <png\|jpeg\|bmp>` | 画像またはフォルダを一括変換します.`jpg` は `jpeg` の別名です.`--out <フォルダ>` 省略時は各入力の場所の `変換後_形式名` へ保存します.`--recursive` でフォルダを再帰検索し,同形式はスキップします.JPEG/BMPの透過部分は白で合成します. |
| `transparent <入力画像>` | 透過処理してPNGを保存します.`--mode <fill\|protected\|color>` は連続領域 / 主線保護 / 同色全体です.既定は `fill` です. |
| `resize <入力画像> --scale <1〜1000>` | 整数のパーセントで指定し,ニアレストネイバーでピクセル境界を維持してPNGを保存します. |
| `crop <入力画像> --rect <x,y,w,h>` | 必須の `--rect` で指定した四角形を切り抜いてPNGを保存します.画像からはみ出す指定や正でない幅・高さは引数エラー(終了コード2)になります. |
| `info <入力画像>` | 幅,高さ,完全透過と半透明の画素数,透過の有無を表示します. |

`transparent` は `--point x,y` と `--rect x,y,w,h` を複数指定できます.`--corners` は四隅を起点にし,point/color/rect がない場合の既定動作です.
`--color "#RRGGBB"` は color モードの基準色を直接指定します.`--tolerance 0〜255` は誤差許容度,`--alpha 0〜255` は処理後の不透明度で,いずれも既定は0です.
point/corners/color → rect → `--finish` (ふちのなじませ)の順に適用します.完全透過の起点はスキップし,範囲外の座標は引数エラーになります.

`transparent`, `resize`, `crop` の `--out <出力.png>` 省略時は,それぞれ入力と同じフォルダに `<入力名>_transparent.png`, `<入力名>_<scale>percent.png`, `<入力名>_crop.png` を保存します.
`--overwrite` で同名を上書きできます.省略時,convert は `_1`, `_2` の連番で保存し,transparent / resize / crop は既存の出力先があると終了コード1になります.

```text
Ninja_Gecho.exe convert images --format png --recursive --out converted --json
Ninja_Gecho.exe transparent input.png --corners --tolerance 10 --out transparent.png
Ninja_Gecho.exe transparent input.png --mode color --color "#FFFFFF" --rect 10,10,20,20 --finish
Ninja_Gecho.exe resize input.png --scale 200 --out large.png
Ninja_Gecho.exe crop input.png --rect 10,10,100,80 --out crop.png --json
Ninja_Gecho.exe info input.png --json
```

`--json` は標準出力にJSONを1オブジェクトだけ出力します.パスは実行時に絶対パスへ正規化され,通常のエラーは標準エラーへ出力します.JSONでのエラーは `success: false` と `error` で取得でき,一括変換の部分失敗は `failed` の一覧と標準エラーで確認できます.

終了コード / Exit codes: `0` = 成功, `1` = 処理失敗(一部失敗を含む), `2` = 引数エラー.
WinExeのため,cmdで終了を待つ場合は `start /wait Ninja_Gecho.exe ...`,PowerShellでは `Start-Process -Wait` または出力をパイプしてください.

## Protected Bucket Notes

主線保護塗りつぶしは,クリックした背景色と異なる暗い線を temporary barrier として扱います.  
It expands detected line pixels slightly, so small gaps in broken outlines are treated as closed while filling.

線が薄い場合や背景とのコントラストが低い場合は,通常の塗りつぶしと誤差許容度を使い分けてください.

## Deletion Method / 削除方法

`Ninja_Gecho.exe` が入ったフォルダごと削除してください.  
No registry entries are created by this application.

## Credits

Ninja_Gecho is created by `C2H4`.  

## Disclaimer / 免責事項

本ソフトウェアの使用によって生じたいかなる損害についても,作者は一切の責任を負いません.  
I assume no responsibility whatsoever for any damages incurred through the use of this software.
