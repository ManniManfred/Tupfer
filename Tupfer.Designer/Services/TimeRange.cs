namespace Tupfer.Designer.Services;

/// <summary>Bereich einer Aufnahme als Anteile (0–1) ihrer Länge, z. B. eine herausgeschnittene Stelle.</summary>
public readonly record struct TimeRange(double Start, double End)
{
    public double Length => End - Start;

    public bool Contains(double x) => x >= Start && x <= End;
}
