using System.Windows.Media;

namespace ConcertoDock.Views;

/// <summary>Ikon padat untuk bar di bawah notch, digambar sendiri di kotak 22x22.</summary>
internal static class NotchIcons
{
    private const string ClipShape = "M8.9,1.2 H13.1 A1.5,1.5 0 0 1 14.6,2.7 V4.3 A1.5,1.5 0 0 1 13.1,5.8 H8.9 A1.5,1.5 0 0 1 7.4,4.3 V2.7 A1.5,1.5 0 0 1 8.9,1.2 Z";
    private const string CloudShape = "M5.4,20 A4.4,4.4 0 0 1 5,11.3 A5.4,5.4 0 0 1 15.1,10.9 A4.6,4.6 0 0 1 15.2,20 Z";

    public static readonly Geometry Home = Build("M11,1.8 L20.4,10.1 A1.1,1.1 0 0 1 19.7,12 H18.6 V18.8 A1.7,1.7 0 0 1 16.9,20.5 H13.6 V15 A1,1 0 0 0 12.6,14 H9.4 A1,1 0 0 0 8.4,15 V20.5 H5.1 A1.7,1.7 0 0 1 3.4,18.8 V12 H2.3 A1.1,1.1 0 0 1 1.6,10.1 Z");
    public static readonly Geometry Music = Build("M7.2,5 A1.4,1.4 0 0 1 8.3,3.6 L18.2,1.5 A1.2,1.2 0 0 1 19.6,2.7 V15.3 A3.4,2.9 0 1 1 17.2,12.5 V7.2 L9.6,8.8 V18.1 A3.4,2.9 0 1 1 7.2,15.3 Z");
    public static readonly Geometry Stopwatch = Build("M2.6,12.6 A8.4,8.4 0 1 1 19.4,12.6 A8.4,8.4 0 1 1 2.6,12.6 Z", "M9,1.7 H13 M11,1.7 V5 M17.6,4.9 L18.9,6.2", 2.1, "M11,8 V12.8 L13.9,14.6", 1.9);
    public static readonly Geometry Tasks = Build("M7.2,1.8 H14.8 A5.4,5.4 0 0 1 20.2,7.2 V14.8 A5.4,5.4 0 0 1 14.8,20.2 H7.2 A5.4,5.4 0 0 1 1.8,14.8 V7.2 A5.4,5.4 0 0 1 7.2,1.8 Z", cut: "M6.7,11.4 L9.7,14.3 L15.4,8", cutWidth: 2.1);
    public static readonly Geometry Calendar = Build("M5.8,3.6 H16.2 A4,4 0 0 1 20.2,7.6 V16.4 A4,4 0 0 1 16.2,20.4 H5.8 A4,4 0 0 1 1.8,16.4 V7.6 A4,4 0 0 1 5.8,3.6 Z", "M6.8,2 V5 M15.2,2 V5", 2.2, "M1,8.7 H21 M6.7,12.9 H6.71 M11,12.9 H11.01 M15.3,12.9 H15.31 M6.7,16.7 H6.71 M11,16.7 H11.01", 1.7);
    public static readonly Geometry Moon = Build("M10.2,3.4 A8.6,8.6 0 1 0 18.6,14.8 A7.3,7.3 0 0 1 10.2,3.4 Z M16.6,1.8 L17.6,3.9 L19.9,4.2 L18.2,5.8 L18.6,8.1 L16.6,7 L14.6,8.1 L15,5.8 L13.3,4.2 L15.6,3.9 Z");
    public static readonly Geometry Weather = Geometry.Combine(
        Build("M11.5,6.6 A3.7,3.7 0 1 1 18.9,6.6 A3.7,3.7 0 1 1 11.5,6.6 Z", "M15.2,0.9 V1.3 M20.9,6.6 H20.5 M19.2,2.6 L18.9,2.9 M11.2,2.6 L11.5,2.9 M19.2,10.6 L18.9,10.3", 1.7, CloudShape, 3),
        Geometry.Parse(CloudShape), GeometryCombineMode.Union, null, 0.01, ToleranceType.Absolute);
    public static readonly Geometry Drop = Build("M11,1.5 C11,1.5 4,9.3 4,13.9 A7,6.9 0 0 0 18,13.9 C18,9.3 11,1.5 11,1.5 Z", cut: "M7.6,14.2 A3.5,3.4 0 0 0 10.4,17.3", cutWidth: 1.7);
    public static readonly Geometry Bell = Build("M11,2.2 A5.7,5.7 0 0 0 5.3,7.9 V11.4 L3.4,14.5 A1.1,1.1 0 0 0 4.3,16.2 H17.7 A1.1,1.1 0 0 0 18.6,14.5 L16.7,11.4 V7.9 A5.7,5.7 0 0 0 11,2.2 Z", "M9.7,19 H12.3", 2);
    public static readonly Geometry Folder = Build("M3.9,3.4 H8 A2.2,2.2 0 0 1 9.7,4.2 L10.9,5.6 H18.1 A2.4,2.4 0 0 1 20.5,8 V16.6 A2.8,2.8 0 0 1 17.7,19.4 H4.3 A2.8,2.8 0 0 1 1.5,16.6 V5.8 A2.4,2.4 0 0 1 3.9,3.4 Z", cut: "M0,9.2 H22", cutWidth: 1.5);
    public static readonly Geometry Clipboard = Geometry.Combine(
        Build("M6.4,3 H15.6 A3.4,3.4 0 0 1 19,6.4 V17.2 A3.4,3.4 0 0 1 15.6,20.6 H6.4 A3.4,3.4 0 0 1 3,17.2 V6.4 A3.4,3.4 0 0 1 6.4,3 Z", cut: ClipShape + " M7.4,11.4 H14.6 M7.4,15.2 H11.8", cutWidth: 1.9),
        Geometry.Parse(ClipShape), GeometryCombineMode.Union, null, 0.01, ToleranceType.Absolute);
    public static readonly Geometry Sliders = Build("", "M1.6,6.8 H10.4 M16.6,6.8 H20.4 M10.4,6.8 A3.1,3.1 0 1 1 16.6,6.8 A3.1,3.1 0 1 1 10.4,6.8 M1.6,15.2 H5.4 M11.6,15.2 H20.4 M5.4,15.2 A3.1,3.1 0 1 1 11.6,15.2 A3.1,3.1 0 1 1 5.4,15.2", 2);
    public static readonly Geometry Gear = Build("M4.4,11 A6.6,6.6 0 1 1 17.6,11 A6.6,6.6 0 1 1 4.4,11 Z", "M11,2.9 V19.1 M2.9,11 H19.1 M5.27,5.27 L16.73,16.73 M16.73,5.27 L5.27,16.73", 3.4, "M11,11 H11.01", 5.6);

    public static readonly Geometry Plus = Build("", "M8,2.6 V13.4 M2.6,8 H13.4", 2.3);
    public static readonly Geometry Pencil = Build("M2.2,13.8 L3.3,9.8 L10.9,2.2 A1.7,1.7 0 0 1 13.3,2.2 L13.8,2.7 A1.7,1.7 0 0 1 13.8,5.1 L6.2,12.7 Z");
    public static readonly Geometry Check = Build("", "M2.6,8.6 L6.3,12.2 L13.4,4.4", 2.3);
    public static readonly Geometry Grow = Build("M8.4,1.4 H14.6 V7.6 Z M7.6,14.6 H1.4 V8.4 Z", "M4.4,11.6 L11.6,4.4", 2);
    public static readonly Geometry Shrink = Build("M8.8,1.6 V7.2 H14.4 Z M7.2,14.4 V8.8 H1.6 Z", "M11,5 L14,2 M5,11 L2,14", 2);

    /// <summary>Bidang ditambah garis tebal, lalu dilubangi garis lain, supaya cukup diwarnai satu warna.</summary>
    private static Geometry Build(string solid, string line = "", double lineWidth = 0, string cut = "", double cutWidth = 0)
    {
        var shape = Geometry.Parse(solid);
        if (line != "") shape = Geometry.Combine(shape, Widen(line, lineWidth), GeometryCombineMode.Union, null, 0.01, ToleranceType.Absolute);
        if (cut != "") shape = Geometry.Combine(shape, Widen(cut, cutWidth), GeometryCombineMode.Exclude, null, 0.01, ToleranceType.Absolute);
        shape.Freeze();
        return shape;

        static Geometry Widen(string path, double width) => Geometry.Parse(path).GetWidenedPathGeometry(
            new Pen(Brushes.Black, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, 0.01, ToleranceType.Absolute);
    }
}
