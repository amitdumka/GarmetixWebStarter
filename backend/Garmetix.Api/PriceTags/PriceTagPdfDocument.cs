using System.Globalization;
using System.Text;
using Garmetix.Api.Purchase;
using ZXing.OneD;

namespace Garmetix.Api.PriceTags;

internal static class PriceTagPdfDocument
{
    private const double PointsPerDot = 72.0 / 203.2;
    private const int Width = 400;
    private const int BarcodeModule = 2;
    private const int BarcodeLeft = 54;
    private const int RightQuietZone = 20;
    private const int QuietZoneModules = 10;

    public static bool CanEncode(string barcode)
        => barcode.Length is > 0 and <= 30 && barcode.All(ch => ch is >= ' ' and <= '~')
           && new Code128Writer().encode(barcode).Length * BarcodeModule <= Width - BarcodeLeft - RightQuietZone;

    public static byte[] Build(PriceTagPreviewDto preview, string? layout)
    {
        var height = PriceTagEndpoints.LabelHeight(preview.LabelSize) * 8;
        var royalwood = string.Equals(layout, "royalwood", StringComparison.OrdinalIgnoreCase);
        var pages = preview.Labels.Select(label => DrawLabel(label, height, royalwood)).ToArray();
        return PurchasePdfDocument.BuildPdf(Points(Width), Points(height), pages);
    }

    private static string DrawLabel(PriceTagLabelDto label, int height, bool royalwood)
    {
        var page = new StringBuilder("0 g\n");
        var topOffset = height == 400 ? 35 : 0;
        const int left = 52;
        var name = label.ProductName;
        if (royalwood)
        {
            if (name.StartsWith("RW", StringComparison.OrdinalIgnoreCase) && name.Length > 2 && name[2] != ' ')
                name = "RW " + name[2..];

            var heading = $"Royalwood {label.Category}".Trim();
            Text(heading, Math.Max(left, 380 - heading.Length * 11), 12, 20, bold: true);
            Text("SAMRAT", 30, 114, 20, bold: true, vertical: true);
            Bar(38, 12, 2, 102);
            Text(label.Colour ?? string.Empty, left, 75, 19, bold: true);
            Text($"SIZE {label.Size}", 236, 75, 20, bold: true);
        }
        else
        {
            Text(label.Brand ?? string.Empty, left, 12, 20, bold: true);
        }

        Text(name[..Math.Min(28, name.Length)], left, 34, 19);
        if (name.Length > 28) Text(name[28..], left, 54, 19);
        Text($"Rs. {label.Mrp.ToString("0.##", CultureInfo.InvariantCulture)} /-", left, 99, 20, bold: true);

        var barcodeTop = 122 + topOffset;
        var showOrigin = royalwood && height >= 240;
        var barcodeHeight = height == 400 ? 116 : height - (showOrigin ? 171 : 151);
        var modules = new Code128Writer().encode(label.Barcode);
        // Use whole printer dots and reserve a clear zone on both sides.
        var moduleWidth = royalwood ? Width / (modules.Length + 2 * QuietZoneModules) : BarcodeModule;
        var barcodeWidth = modules.Length * moduleWidth;
        var barcodeLeft = royalwood ? (Width - barcodeWidth) / 2 : BarcodeLeft;
        for (var index = 0; index < modules.Length; index++)
            if (modules[index]) Bar(barcodeLeft + index * moduleWidth, barcodeTop, moduleWidth, barcodeHeight);

        var barcodeTextLeft = royalwood ? (Width - label.Barcode.Length * 11) / 2 : BarcodeLeft;
        Text(label.Barcode, barcodeTextLeft, barcodeTop + barcodeHeight + 6, 19);
        if (showOrigin) Text("Made In India", 154, barcodeTop + barcodeHeight + 29, 15);
        return page.ToString();

        void Text(string value, int x, int y, int size, bool bold = false, bool vertical = false)
        {
            var escaped = new StringBuilder();
            foreach (var character in value)
            {
                if (character is '(' or ')' or '\\') escaped.Append('\\').Append(character);
                else if (character is >= ' ' and <= '~') escaped.Append(character);
                else if (character is >= '\u00a0' and <= '\u00ff') escaped.Append('\\').Append(Convert.ToString(character, 8).PadLeft(3, '0'));
                else escaped.Append('?');
            }

            var transform = vertical ? "0 1 -1 0" : "1 0 0 1";
            var baseline = vertical ? height - y : height - y - size;
            page.Append(CultureInfo.InvariantCulture, $"BT /{(bold ? "F2" : "F1")} {Points(size):0.###} Tf {transform} {Points(x):0.###} {Points(baseline):0.###} Tm ({escaped}) Tj ET\n");
        }

        void Bar(int x, int y, int width, int barHeight)
            => page.Append(CultureInfo.InvariantCulture, $"{Points(x):0.###} {Points(height - y - barHeight):0.###} {Points(width):0.###} {Points(barHeight):0.###} re f\n");
    }

    private static double Points(double dots) => dots * PointsPerDot;
}
