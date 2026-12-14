using Tupfer.Designer.Services;
using Xunit;

namespace Tupfer.Designer.Tests;

/// <summary>Hängende Druckaufträge erkennen: Ausgaben von lp, lpstat, lpoptions und ipptool (wie beim Lexmark mit leerem Cyan-Toner).</summary>
public class CupsJobStatusTests
{
    const string Jobs =
        "Lexmark_CS310dn-42      manni         15203328   Mon Dec 14 20:54:15 2026\n" +
        "\tStatus: Sending data to printer.\n" +
        "\tqueued for Lexmark_CS310dn\n" +
        "Lexmark_CS310dn-43      manni         15203328   Mon Dec 14 20:55:40 2026\n" +
        "\tStatus: No suitable destination host found by cups-browsed, retrying later\n" +
        "\tAlerts: job-printing\n" +
        "\tqueued for Lexmark_CS310dn\n" +
        "Anderer-7               manni         1024       Mon Dec 14 20:56:00 2026\n" +
        "\tqueued for Anderer\n";

    [Fact]
    public void AuftragsnummerAusLp()
    {
        Assert.Equal("Lexmark_CS310dn-43", CupsJobStatus.JobId("request id is Lexmark_CS310dn-43 (1 file(s))\n"));
        Assert.Null(CupsJobStatus.JobId(""));
    }

    [Fact]
    public void StatuszeileDesAuftrags()
    {
        Assert.Equal("No suitable destination host found by cups-browsed, retrying later", CupsJobStatus.Status(Jobs, "Lexmark_CS310dn-43"));
        Assert.Equal("Sending data to printer.", CupsJobStatus.Status(Jobs, "Lexmark_CS310dn-42"));
        Assert.Equal("", CupsJobStatus.Status(Jobs, "Anderer-7"));
        // Nicht mehr in der Liste = fertig übergeben; „-4“ ist nicht „-43“
        Assert.Null(CupsJobStatus.Status(Jobs, "Lexmark_CS310dn-4"));
        Assert.Null(CupsJobStatus.Status("", "Lexmark_CS310dn-43"));
    }

    [Theory]
    [InlineData("No suitable destination host found by cups-browsed, retrying later", true)]
    [InlineData("Waiting for printer to become available.", true)]
    [InlineData("The printer is not responding.", true)]
    [InlineData("Sending data to printer.", false)]
    [InlineData("", false)]
    public void HaengenderAuftrag(string status, bool stuck) => Assert.Equal(stuck, CupsJobStatus.IsStuck(status));

    [Fact]
    public void GeraeteadresseAusLpoptions()
    {
        Assert.Equal("ipps://Lexmark%20CS310dn._ipps._tcp.local/",
            CupsJobStatus.DeviceUri("copies=1 device-uri=ipps://Lexmark%20CS310dn._ipps._tcp.local/ finishings=3 printer-is-shared=false"));
        Assert.Null(CupsJobStatus.DeviceUri("device-uri=implicitclass://Lexmark_CS310dn/ copies=1"));
        Assert.Null(CupsJobStatus.DeviceUri("copies=1"));
    }

    [Fact]
    public void DruckermeldungAusIpptool()
    {
        const string output =
            "    Get printer attributes using get-printer-attributes                  [PASS]\n" +
            "        printer-is-accepting-jobs (boolean) = false\n" +
            "        printer-state (enum) = stopped\n" +
            "        printer-state-message (textWithoutLanguage) = Printer is stopped.\n" +
            "        printer-state-reasons (keyword) = toner-empty-error\n" +
            "        printer-alert-description (textWithoutLanguage) = Replace cyan cartridge, 0 estimated pages remain \\[88.38]\n";
        Assert.Equal("Toner leer – „Replace cyan cartridge, 0 estimated pages remain [88.38]“", CupsJobStatus.PrinterProblem(output));
        Assert.Equal("", CupsJobStatus.PrinterProblem("        printer-state-reasons (keyword) = none\n"));
        Assert.Equal("Papierstau, Klappe offen",
            CupsJobStatus.PrinterProblem("        printer-state-reasons (1setOf keyword) = media-jam-error,cover-open-warning,other-report\n"));
    }

    [Fact]
    public void UnbekannterGrundBleibt() => Assert.Equal("spool-area-full", CupsJobStatus.Reason("spool-area-full"));
}
