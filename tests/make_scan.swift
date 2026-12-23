// 把範例試題轉成只有圖片的 PDF，模擬掃描檔（在 macOS 上執行）：
//   swift tests/make_scan.swift tests/200_sample.pdf tests/201_scan.pdf
import PDFKit

let source = PDFDocument(url: URL(fileURLWithPath: CommandLine.arguments[1]))!
let output = CGContext(URL(fileURLWithPath: CommandLine.arguments[2]) as CFURL, mediaBox: nil, nil)!
let scale = 200.0 / 72.0
for i in 0..<source.pageCount {
    let page = source.page(at: i)!
    var box = page.bounds(for: .mediaBox)
    let image = CGContext(data: nil, width: Int(box.width * scale), height: Int(box.height * scale), bitsPerComponent: 8,
                          bytesPerRow: 0, space: CGColorSpaceCreateDeviceGray(), bitmapInfo: 0)!
    image.setFillColor(gray: 1, alpha: 1)
    image.fill(CGRect(x: 0, y: 0, width: image.width, height: image.height))
    image.scaleBy(x: scale, y: scale)
    page.draw(with: .mediaBox, to: image)
    output.beginPage(mediaBox: &box)
    output.draw(image.makeImage()!, in: box)
    output.endPage()
}
output.closePDF()
