"""產生測試用的 HTML，再用 Chrome 印成 PDF（自製內容，不是真正的試題）：

    python3 tests/make_sample.py > sample.html
    chrome --headless --no-pdf-header-footer --print-to-pdf=tests/200_sample.pdf sample.html
"""
TEXT = "請設計一個程式，讀入測試資料並輸出結果。每個測試檔包含多組資料，以逗號分隔。<br>"


def page(number, body, bottom=""):
    return (f'<div class="page">{body}<div class="bottom">{bottom}</div>'
            f'<div class="number">{number}</div></div>')


pages = [
    page(1, "<h3>電腦軟體設計 測試用試卷</h3>試卷說明：本試卷共六題，每題配分不相同。<br><br>"
            "<b>試題一：設計一支 巴斯卡三角形 程式 (17 分)</b><br>" + TEXT * 4,
         # 靠近頁尾、只有數字的範例輸出，不能當成頁碼
         "範例輸出：<br>1 4 6 4 1"),
    page(2, "<b>試題二：最短配送路線(Shortest Delivery Path) (17 分)</b><br>" + TEXT * 4,
         "範例輸出：<br>8<br>11"),
    # 前一題的表格緊貼下一題標題
    page(3, "<b>題目3：資料封包重組器 (16 分)</b><br>" + TEXT * 4
            + '<table><tr><td>繼續：請按1，結束：請按0：</td></tr></table>'
            + '<b class="tight">試題 4：霍夫曼編碼(Huffman encoding) (17 分)</b><br>' + TEXT * 6),
    # 第 4 題跨頁
    page(4, "第四題的後半段內容。<br>" + TEXT * 4
            + "<br><b>第五題：共享停車位 (16 分)</b><br>" + TEXT * 4),
    page(5, "<b>試題六：影像處理之邊緣偵測 (17 分)</b><br>" + TEXT * 5),
]

print("""<!DOCTYPE html><meta charset="utf-8"><style>
@page { size: A4; margin: 0 }
body { margin: 0; font-family: "Songti TC", "PMingLiU", serif; font-size: 13pt; line-height: 1.7 }
.page { height: 296mm; position: relative; padding: 18mm; box-sizing: border-box; page-break-after: always; overflow: hidden }
.bottom { position: absolute; left: 18mm; bottom: 22mm }
.number { position: absolute; right: 18mm; bottom: 8mm; font-size: 10pt }
table { width: 100%; border: 1.5px solid #000; border-collapse: collapse; line-height: 1.2 }
td { padding: 0 2mm 0.3mm }
.tight { display: inline-block; line-height: 1.25 }
</style>""" + "".join(pages))
