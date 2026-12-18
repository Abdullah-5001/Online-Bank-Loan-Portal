using System.Text;

namespace LoanPortal.Infrastructure.Seeding;

/// <summary>Generates small, valid single-page PDFs used as demo documents for the seeded applications.</summary>
internal static class SamplePdf
{
    public static byte[] Create(string title, IEnumerable<string> lines)
    {
        static string Esc(string s) => s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

        var content = new StringBuilder();
        content.Append("0.12 0.23 0.54 rg 0 792 612 -70 re f\n");
        content.Append("BT /F2 18 Tf 1 1 1 rg 50 750 Td (Harbor Bank - Demo Document) Tj ET\n");
        content.Append($"BT /F2 15 Tf 0.04 0.12 0.23 rg 50 680 Td ({Esc(title)}) Tj ET\n");
        var y = 650;
        foreach (var line in lines)
        {
            content.Append($"BT /F1 11 Tf 0.2 0.25 0.32 rg 50 {y} Td ({Esc(line)}) Tj ET\n");
            y -= 20;
        }
        content.Append("BT /F1 9 Tf 0.45 0.45 0.45 rg 50 60 Td (Sample data generated for local demonstration only. Not a real document.) Tj ET\n");
        var stream = content.ToString();

        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R /F2 6 0 R >> >> >>",
            $"<< /Length {Encoding.ASCII.GetByteCount(stream)} >>\nstream\n{stream}endstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>"
        };

        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(pdf.ToString()));
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) pdf.Append($"{o:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }
}
