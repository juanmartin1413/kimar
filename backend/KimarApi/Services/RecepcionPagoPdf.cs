using System.Globalization;
using System.Text;
using KimarApi.Models.Entities;

namespace KimarApi.Services;

// PDF descargable, con el mismo logo incorporado que los comprobantes fiscales.
public static class RecepcionPagoPdf
{
    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)").Replace("\r", " ").Replace("\n", " ");
    private static string Peso(decimal n) => "$ " + n.ToString("N2", CultureInfo.GetCultureInfo("es-AR"));
    // Standard Helvetica widths, as used by the fiscal documents. Wrap by actual
    // available space rather than a character count (especially for long names).
    private static decimal Width(string value, int size)
    {
        int[] widths = [278,278,355,556,556,889,667,191,333,333,389,584,278,333,278,278,
            556,556,556,556,556,556,556,556,556,556,278,278,584,584,584,556,1015,
            667,667,722,722,667,611,778,722,278,500,667,556,833,722,778,667,778,722,667,611,722,667,944,667,667,611,
            278,278,278,469,556,333,556,556,500,556,556,278,556,556,222,222,500,222,833,556,556,556,556,333,500,278,556,500,722,500,500,500,334,260,334,584];
        var sum = 0;
        foreach (var ch in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            sum += ch is >= ' ' and <= '~' ? widths[ch - 32] : 556;
        }
        return sum * size / 1000m;
    }
    private static IEnumerable<string> Wrap(string text, decimal maxWidth, int size)
    {
        foreach (var paragraph in text.Replace("\r", "").Split('\n'))
        {
            var rest = paragraph;
            while (Width(rest, size) > maxWidth)
            {
                var fit = 1;
                while (fit < rest.Length && Width(rest[..(fit + 1)], size) <= maxWidth) fit++;
                var cut = rest.LastIndexOf(' ', fit, fit);
                if (cut < 1) cut = fit;
                yield return rest[..cut];
                rest = rest[cut..].TrimStart();
            }
            yield return rest;
        }
    }

    public static byte[] Render(RecepcionPago recepcion) => RenderDocumento(recepcion, null);
    public static byte[] Constancia(Venta venta) => RenderDocumento(null, venta);

    private static byte[] RenderDocumento(RecepcionPago? recepcion, Venta? venta)
    {
        const string navy = "0.02 0.12 0.20", gold = "0.72 0.62 0.35";
        var pages = new List<StringBuilder>();
        StringBuilder page = null!;
        var y = 0;
        void Text(string text, int x, int atY, int size = 10, bool bold = false, string color = navy) =>
            page.Append($"{color} rg BT /F{(bold ? 2 : 1)} {size} Tf {x} {atY} Td ({Escape(text)}) Tj ET\n");
        void NewPage()
        {
            page = new(); pages.Add(page);
            page.Append("q 64 0 0 64 36 744 cm /Logo Do Q\n");
            Text("KIMAR", 118, 785, 24, true);
            Text("MARISCOS PREMIUM", 118, 764, 9);
            if (recepcion != null)
            {
                Text("RECEPCIÓN", 385, 790, 15, true);
                Text($"N° {($"RP-{recepcion.Numero:D8}")}", 385, 769);
                Text("CONSTANCIA DE PAGO", 385, 752, 8);
            }
            else Text("ANULACIÓN DE VENTA", 350, 780, 14, true);
            page.Append($"{gold} rg 36 731 523 3 re f\n");
            y = 710;
        }
        void Ensure(int height) { if (y - height < 70) NewPage(); }
        void Lines(string text, bool bold = false, int size = 11)
        {
            foreach (var line in Wrap(text, bold ? 465 : 499, size)) { Ensure(17); Text(line, 48, y, size, bold); y -= 17; }
        }
        void Field(string label, string value)
        {
            Ensure(60);
            Text(label, 48, y, 8, true, "0.35 0.4 0.4"); y -= 20;
            Lines(value); y -= 18;
        }
        NewPage();
        y = 700;
        if (venta?.Anulacion is { } a)
        {
            Lines("Constancia interna · Sin valor fiscal", true, 13); y -= 16;
            Field("IDENTIFICADOR", $"AV-{a.OperacionId}");
            Field("CLIENTE Y REMITO", $"{venta.Cliente.Nombre} · {venta.NroRemito}");
            Field("REGISTRO", $"{venta.AnuladaEn?.AddHours(-3):dd/MM/yyyy HH:mm} · {a.Responsable}");
            Field("MOTIVO", $"{a.Motivo} · {a.Observaciones}");
            Field("IMPORTE ORIGINAL", Peso(venta.Total));
            Field("DEUDA CANCELADA / SALDO LIBERADO", $"{Peso(a.DeudaCancelada)} / {Peso(a.Liberado)}");
            Field("FACTURA Y ESTADO FISCAL", $"{venta.NroFactura} · {AnulacionService.EstadoFiscal(venta)} {a.NcExterna}");
            foreach (var l in AnulacionService.Lineas(venta))
                Lines($"{l.Nombre} ({l.Unidad}) · Reingreso {l.Reingresado} · Pérdida {l.Perdido} · Pendiente {l.Pendiente}");
        }
        else if (recepcion != null)
        {
            Lines("CONSTANCIA DE RECEPCIÓN DE PAGO", true, 13); y -= 16;
            if (recepcion.Estado == "anulado")
            {
                page.Append($"0.99 0.93 0.93 rg 36 {y - 33} 523 44 re f\n");
                Text("ANULADA · SIN VALIDEZ COMO CONSTANCIA DE PAGO", 48, y - 7, 10, true, "0.65 0.12 0.12");
                y -= 57;
            }
            page.Append($"0.95 0.96 0.96 rg 36 {y - 84} 523 98 re f\n{gold} rg 36 {y - 84} 3 98 re f\n");
            Text("IMPORTE RECIBIDO", 48, y - 5, 9, true);
            Text(Peso(recepcion.Monto), 48, y - 40, 26, true);
            var medio = recepcion.FormaPago switch { "efectivo" => "Efectivo", "cheque" => "Cheque", "transferencia" => "Transferencia", _ => recepcion.FormaPago };
            Text("Medio de pago: " + medio, 48, y - 64);
            y -= 117;
            Field("CLIENTE", recepcion.ClienteNombre);
            Field("RECIBIDO POR", recepcion.ReceptorNombre);
            Field("FECHA Y HORA (APROXIMADA) DE RECEPCIÓN", recepcion.Fecha.ToString("dd/MM/yyyy") +
                (recepcion.Hora.HasValue ? " · " + recepcion.Hora.Value.ToString("HH:mm") + " h" : " · Hora no registrada"));
            Ensure(100);
            page.Append($"{gold} RG 0.6 w 36 {y} m 559 {y} l S\n");
            y -= 24;
            Lines("ALCANCE DE ESTA CONSTANCIA", true, 8); y -= 3;
            Lines("Esta constancia acredita la recepción del importe indicado por la persona identificada. " +
                "No implica la cancelación total de la cuenta del cliente ni reemplaza la factura correspondiente.", size: 10);
        }
        using var logo = typeof(RecepcionPagoPdf).Assembly.GetManifestResourceStream("KimarApi.Assets.kimar-logo.jpg")!;
        using var buffer = new MemoryStream(); logo.CopyTo(buffer);
        var hex = Convert.ToHexString(buffer.ToArray()) + ">";
        var objects = new List<string> { "", "",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>",
            $"<< /Type /XObject /Subtype /Image /Width 1024 /Height 1024 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter [/ASCIIHexDecode /DCTDecode] /Length {hex.Length} >>\nstream\n{hex}\nendstream" };
        var ids = new List<int>();
        for (var i = 0; i < pages.Count; i++)
        {
            page = pages[i];
            Text("Ventas: +54 9 11 3012-3555 | Adm.: +54 9 11 2572-7299 | ventas@kimarcompany.com", 36, 55, 8);
            if (recepcion != null)
            {
                Text("Documento no válido como factura. Constancia de recepción de pago.", 36, 40, 8);
                Text($"KIMAR | Recepción {($"RP-{recepcion.Numero:D8}")} | Página {i + 1} de {pages.Count}", 36, 24, 8);
            }
            else Text($"KIMAR | Anulación de venta | Página {i + 1} de {pages.Count}", 36, 24, 8);
            var id = objects.Count + 1; ids.Add(id);
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> /XObject << /Logo 5 0 R >> >> /Contents {id + 1} 0 R >>");
            var content = page.ToString(); objects.Add($"<< /Length {Encoding.Latin1.GetByteCount(content)} >>\nstream\n{content}endstream");
        }
        objects[0] = "<< /Type /Catalog /Pages 2 0 R >>";
        objects[1] = $"<< /Type /Pages /Count {pages.Count} /Kids [{string.Join(" ", ids.Select(id => $"{id} 0 R"))}] >>";
        using var output = new MemoryStream();
        void Write(string s) => output.Write(Encoding.Latin1.GetBytes(s));
        Write("%PDF-1.4\n"); var offsets = new List<long>();
        for (var i = 0; i < objects.Count; i++) { offsets.Add(output.Position); Write($"{i + 1} 0 obj\n{objects[i]}\nendobj\n"); }
        var xref = output.Position; Write($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets) Write($"{offset:D10} 00000 n \n");
        Write($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return output.ToArray();
    }
}
