namespace Shotfy;

internal static class UiFonts
{
    private const string Family = "Malgun Gothic";
    // Use point units so WinForms can scale the 96-DPI pixel sizes per monitor.
    public static Font Small { get; } = new(Family, 12 * .75f, FontStyle.Regular, GraphicsUnit.Point);
    public static Font Regular { get; } = new(Family, 15 * .75f, FontStyle.Regular, GraphicsUnit.Point);
}
