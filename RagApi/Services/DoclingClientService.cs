using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RagApi.Services
{
    public partial class DoclingClientService
    {
        private readonly HttpClient _httpClient;

        public DoclingClientService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<string> ConvertToMarkdownAsync(IFormFile file, CancellationToken ct = default)
        {
            // 1. Rýchle čítanie textovej vrstvy
            var markdown = await SendToDoclingAsync(file, forceOcr: false, ct);

            // 2. Fallback na EasyOCR pri starých CAD/Windows-1250 fontoch
            if (HasBrokenFonts(markdown))
            {
                markdown = await SendToDoclingAsync(file, forceOcr: true, ct);
                markdown = CleanSlovakOcrArtifacts(markdown);
            }

            return markdown;
        }

        private async Task<string> SendToDoclingAsync(IFormFile file, bool forceOcr, CancellationToken ct)
        {
            using var form = new MultipartFormDataContent();
            await using var stream = file.OpenReadStream();

            var fileContent = new StreamContent(stream);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(
                string.IsNullOrWhiteSpace(file.ContentType) ? "application/pdf" : file.ContentType);

            form.Add(fileContent, "files", file.FileName);
            form.Add(new StringContent("md"), "to_formats");
            form.Add(new StringContent("true"), "do_ocr");
            form.Add(new StringContent(forceOcr ? "true" : "false"), "force_ocr");

            // Predvolený EasyOCR so slovenčinou a češtinou
            form.Add(new StringContent("sk"), "ocr_lang");
            form.Add(new StringContent("cs"), "ocr_lang");

            var response = await _httpClient.PostAsync("/v1/convert/file", form, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);

            return doc.RootElement
                      .GetProperty("document")
                      .GetProperty("md_content")
                      .GetString() ?? string.Empty;
        }

        private static bool HasBrokenFonts(string markdown) =>
            string.IsNullOrWhiteSpace(markdown)
            || markdown.Contains("GLYPH&lt;", StringComparison.OrdinalIgnoreCase)
            || markdown.Contains("GLYPH<", StringComparison.OrdinalIgnoreCase)
            || markdown.Contains('\uFFFD');

        private static string CleanSlovakOcrArtifacts(string text)
        {
            // Opraví veľké 'Í' uprostred malých písmen (typická chyba EasyOCR pre slovenské 'ĺ': dÍžky -> dĺžky)
            text = MidWordCapitalIRegex().Replace(text, "$1ĺ$2");
            // Opraví zámenu triedy prostredia betónu XCZ -> XC2
            text = text.Replace("XCZ", "XC2");
            return text;
        }

        [GeneratedRegex(@"([a-záäčďéíĺľňóôŕšťúýž])Í([a-záäčďéíĺľňóôŕšťúýž])")]
        private static partial Regex MidWordCapitalIRegex();


        //public async Task<string> ConvertToMarkdownAsync(IFormFile file, CancellationToken ct = default)
        //{
        //    // 1. Najprv rýchle spracovanie cez textovú vrstvu
        //    var markdown = await SendToDoclingAsync(file, forceOcr: false, ct);

        //    // 2. Ak narazíme na rozbité staré fonty (GLYPH<...>), zopakujeme s vizuálnym OCR
        //    if (HasBrokenFonts(markdown))
        //    {
        //        markdown = await SendToDoclingAsync(file, forceOcr: true, ct);
        //    }

        //    return markdown;
        //}


        //private async Task<string> SendToDoclingAsync(IFormFile file, bool forceOcr, CancellationToken ct)
        //{
        //    using var form = new MultipartFormDataContent();
        //    await using var stream = file.OpenReadStream();

        //    var fileContent = new StreamContent(stream);
        //    fileContent.Headers.ContentType = new MediaTypeHeaderValue(
        //        string.IsNullOrWhiteSpace(file.ContentType) ? "application/pdf" : file.ContentType);

        //    form.Add(fileContent, "files", file.FileName);
        //    form.Add(new StringContent("md"), "to_formats");
        //    form.Add(new StringContent("true"), "do_ocr");
        //    form.Add(new StringContent(forceOcr ? "true" : "false"), "force_ocr");
        //    // prepnutie OCR enginu na rapidocr alebo popripade tesseract - kedze 
        //    // Predvolený easyocr má pri slovenčine občas tendenciu zamieňať 2 za Z a ĺ za Í
        //    //form.Add(new StringContent("rapidocr"), "ocr_engine"); - tu bol problem so slovenskou diaktritikou
        //    //form.Add(new StringContent("tesseract"), "ocr_engine"); - tento bol problem s diakritikou a nasiel my len 7 vektorov - vobec nefungoval


        //    // Jazyk OCR pre slovenskú a českú dokumentáciu (často sa v projektoch miešajú normy STN/ČSN)
        //    form.Add(new StringContent("sk"), "ocr_lang");
        //    form.Add(new StringContent("cs"), "ocr_lang");

        //    var response = await _httpClient.PostAsync("/v1/convert/file", form, ct);
        //    response.EnsureSuccessStatusCode();

        //    var json = await response.Content.ReadAsStringAsync(ct);
        //    using var doc = JsonDocument.Parse(json);

        //    return doc.RootElement
        //              .GetProperty("document")
        //              .GetProperty("md_content")
        //              .GetString() ?? string.Empty;
        //}

        //private static bool HasBrokenFonts(string markdown)
        //{
        //    if (string.IsNullOrWhiteSpace(markdown)) return true;

        //    return markdown.Contains("GLYPH&lt;", StringComparison.OrdinalIgnoreCase)
        //        || markdown.Contains("GLYPH<", StringComparison.OrdinalIgnoreCase)
        //        || markdown.Contains('\uFFFD'); // Znak náhrady  pri zlom kódovaní
        //}
    }
}
