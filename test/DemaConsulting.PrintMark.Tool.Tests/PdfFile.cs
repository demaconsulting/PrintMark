// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     Opens PDF files the way a consumer would, with the PDF library, so that tests assert on what a reader of the
///     file sees and not on the code of the tool.
/// </summary>
internal static class PdfFile
{
    /// <summary>
    ///     Opens a PDF file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The opened document; dispose it when done.</returns>
    public static PdfDocument Open(string path) => PdfDocument.Open(File.ReadAllBytes(path));

    /// <summary>
    ///     Gets the text of all pages, in page order, separated by line feeds.
    /// </summary>
    /// <param name="document">The opened document.</param>
    /// <returns>The plain text of the document.</returns>
    public static string AllText(PdfDocument document) =>
        string.Join(
            '\n',
            Enumerable.Range(0, document.PageCount)
                .Select(index => PdfTextExtractor.Extract(document.Pages[index], null, TestContext.Current.CancellationToken).Text));

    /// <summary>
    ///     Tests whether a file starts with the PDF signature.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns><see langword="true"/> when the file exists and starts with <c>%PDF-</c>.</returns>
    public static bool HasPdfSignature(string path) =>
        File.Exists(path) && File.ReadAllBytes(path).AsSpan().StartsWith("%PDF-"u8);
}
