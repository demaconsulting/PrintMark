using System.Globalization;
using System.Numerics;
using DemaConsulting.CanvasNet.Geometry;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Shapes and path data for <see cref="SvgTranslator"/>: every shape element becomes one path in its own coordinates
///     (moves, lines, cubic curves, and closes) before the transform of the element is applied.
/// </summary>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     The control point distance that makes four cubic curves approximate a circle (4/3 of tan(1/4 of a quarter turn)).
    /// </summary>
    private const double CircleKappa = 0.5522847498307936;

    /// <summary>
    ///     The segments of a path in the coordinates of its element.
    /// </summary>
    private sealed class PathData
    {
        /// <summary>
        ///     Gets the segments in order.
        /// </summary>
        public List<PathVerb> Verbs { get; } = [];

        /// <summary>
        ///     Gets the coordinate pairs of the segments in order.
        /// </summary>
        public List<double> Coordinates { get; } = [];

        /// <summary>
        ///     Gets the commands of the path as they were written: the first segment and the number of segments each one made (a
        ///     command is one segment, except an arc, which becomes several curves). Markers sit on the ends of commands.
        /// </summary>
        public List<(int FirstVerb, int VerbCount)> Commands { get; } = [];

        /// <summary>
        ///     Makes the last <paramref name="count"/> commands one command (the curves an arc was split into).
        /// </summary>
        /// <param name="count">How many commands to join.</param>
        public void JoinLast(int count)
        {
            if (count < 2 || count > Commands.Count)
            {
                return;
            }

            var first = Commands[^count].FirstVerb;
            var total = Commands.Skip(Commands.Count - count).Sum(command => command.VerbCount);
            Commands.RemoveRange(Commands.Count - count, count);
            Commands.Add((first, total));
        }

        /// <summary>
        ///     Starts a subpath.
        /// </summary>
        /// <param name="x">The x coordinate.</param>
        /// <param name="y">The y coordinate.</param>
        public void MoveTo(double x, double y)
        {
            Commands.Add((Verbs.Count, 1));
            Verbs.Add(PathVerb.MoveTo);
            Coordinates.Add(x);
            Coordinates.Add(y);
        }

        /// <summary>
        ///     Adds a line.
        /// </summary>
        /// <param name="x">The x coordinate of the end.</param>
        /// <param name="y">The y coordinate of the end.</param>
        public void LineTo(double x, double y)
        {
            Commands.Add((Verbs.Count, 1));
            Verbs.Add(PathVerb.LineTo);
            Coordinates.Add(x);
            Coordinates.Add(y);
        }

        /// <summary>
        ///     Adds a cubic curve.
        /// </summary>
        /// <param name="x1">The x coordinate of the first control point.</param>
        /// <param name="y1">The y coordinate of the first control point.</param>
        /// <param name="x2">The x coordinate of the second control point.</param>
        /// <param name="y2">The y coordinate of the second control point.</param>
        /// <param name="x">The x coordinate of the end.</param>
        /// <param name="y">The y coordinate of the end.</param>
        public void CurveTo(double x1, double y1, double x2, double y2, double x, double y)
        {
            Commands.Add((Verbs.Count, 1));
            Verbs.Add(PathVerb.CurveTo);
            Coordinates.Add(x1);
            Coordinates.Add(y1);
            Coordinates.Add(x2);
            Coordinates.Add(y2);
            Coordinates.Add(x);
            Coordinates.Add(y);
        }

        /// <summary>
        ///     Closes the current subpath.
        /// </summary>
        public void Close()
        {
            Commands.Add((Verbs.Count, 1));
            Verbs.Add(PathVerb.Close);
        }
    }

    /// <summary>
    ///     Builds the path of a rectangle with optional rounded corners.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width, more than 0.</param>
    /// <param name="height">The height, more than 0.</param>
    /// <param name="rx">The horizontal corner radius, already limited to half the width, or 0.</param>
    /// <param name="ry">The vertical corner radius, already limited to half the height, or 0.</param>
    /// <returns>The closed path.</returns>
    private static PathData RectanglePath(double x, double y, double width, double height, double rx, double ry)
    {
        var path = new PathData();
        if (rx <= 0 || ry <= 0)
        {
            path.MoveTo(x, y);
            path.LineTo(x + width, y);
            path.LineTo(x + width, y + height);
            path.LineTo(x, y + height);
            path.Close();
            return path;
        }

        var kx = rx * CircleKappa;
        var ky = ry * CircleKappa;
        var right = x + width;
        var bottom = y + height;
        path.MoveTo(x + rx, y);
        path.LineTo(right - rx, y);
        path.CurveTo(right - rx + kx, y, right, y + ry - ky, right, y + ry);
        path.LineTo(right, bottom - ry);
        path.CurveTo(right, bottom - ry + ky, right - rx + kx, bottom, right - rx, bottom);
        path.LineTo(x + rx, bottom);
        path.CurveTo(x + rx - kx, bottom, x, bottom - ry + ky, x, bottom - ry);
        path.LineTo(x, y + ry);
        path.CurveTo(x, y + ry - ky, x + rx - kx, y, x + rx, y);
        path.Close();
        return path;
    }

    /// <summary>
    ///     Builds the path of an ellipse (or circle) as four cubic curves.
    /// </summary>
    /// <param name="cx">The x coordinate of the center.</param>
    /// <param name="cy">The y coordinate of the center.</param>
    /// <param name="rx">The horizontal radius, more than 0.</param>
    /// <param name="ry">The vertical radius, more than 0.</param>
    /// <returns>The closed path.</returns>
    private static PathData EllipsePath(double cx, double cy, double rx, double ry)
    {
        var kx = rx * CircleKappa;
        var ky = ry * CircleKappa;
        var path = new PathData();
        path.MoveTo(cx + rx, cy);
        path.CurveTo(cx + rx, cy + ky, cx + kx, cy + ry, cx, cy + ry);
        path.CurveTo(cx - kx, cy + ry, cx - rx, cy + ky, cx - rx, cy);
        path.CurveTo(cx - rx, cy - ky, cx - kx, cy - ry, cx, cy - ry);
        path.CurveTo(cx + kx, cy - ry, cx + rx, cy - ky, cx + rx, cy);
        path.Close();
        return path;
    }

    /// <summary>
    ///     Builds the path of a <c>polyline</c> or <c>polygon</c> from its <c>points</c>.
    /// </summary>
    /// <param name="points">The value of the <c>points</c> attribute.</param>
    /// <param name="close">Whether the shape is a polygon, which is closed.</param>
    /// <returns>The path, or <see langword="null"/> when there are fewer than two points.</returns>
    private static PathData? PolyPath(string points, bool close)
    {
        var numbers = ParseNumberList(points, "point");
        if (numbers.Count < 4)
        {
            return null;
        }

        var path = new PathData();
        path.MoveTo(numbers[0], numbers[1]);
        for (var i = 2; i + 1 < numbers.Count; i += 2)
        {
            path.LineTo(numbers[i], numbers[i + 1]);
        }

        if (close)
        {
            path.Close();
        }

        return path;
    }

    /// <summary>
    ///     Reads the path data of a <c>path</c> element: <c>M L H V C S Q T A Z</c> in absolute and relative form.
    /// </summary>
    /// <remarks>
    ///     Quadratic curves become cubic curves with the exact equivalent control points, and arcs become cubic curves by the
    ///     arc conversion of CanvasNet that draws the same arc as pixels. Data that is not well formed is not drawn in part:
    ///     the whole picture falls back.
    /// </remarks>
    /// <param name="data">The value of the <c>d</c> attribute.</param>
    /// <param name="budget">The number of segments that may still be added; reduced by the segments read.</param>
    /// <returns>The path.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for data that is not well formed or has more segments than the budget.</exception>
    private static PathData ParsePathData(string data, ref int budget)
    {
        var path = new PathData();
        var cursor = new PathCursor(data);
        double currentX = 0, currentY = 0, startX = 0, startY = 0;
        double controlX = 0, controlY = 0;
        var previous = '\0';
        var command = '\0';
        var first = true;

        while (true)
        {
            cursor.SkipSeparators();
            if (cursor.AtEnd)
            {
                break;
            }

            // A letter starts a command; without one the previous command repeats (a moveto repeats as a lineto)
            if (char.IsLetter(cursor.Peek))
            {
                command = cursor.Next();
            }
            else if (command == '\0' || command is 'Z' or 'z')
            {
                throw new SvgUnsupportedException("the path data is not well formed");
            }
            else if (command == 'M')
            {
                command = 'L';
            }
            else if (command == 'm')
            {
                command = 'l';
            }

            if (first && command is not ('M' or 'm'))
            {
                throw new SvgUnsupportedException("the path data does not start with a moveto");
            }

            first = false;
            var relative = char.IsLower(command);
            var offsetX = relative ? currentX : 0;
            var offsetY = relative ? currentY : 0;
            if (--budget < 0)
            {
                throw new SvgUnsupportedException("the drawing has too many operations");
            }

            switch (char.ToUpperInvariant(command))
            {
                case 'M':
                    currentX = offsetX + cursor.Number();
                    currentY = offsetY + cursor.Number();
                    startX = currentX;
                    startY = currentY;
                    path.MoveTo(currentX, currentY);
                    break;
                case 'L':
                    currentX = offsetX + cursor.Number();
                    currentY = offsetY + cursor.Number();
                    path.LineTo(currentX, currentY);
                    break;
                case 'H':
                    currentX = offsetX + cursor.Number();
                    path.LineTo(currentX, currentY);
                    break;
                case 'V':
                    currentY = offsetY + cursor.Number();
                    path.LineTo(currentX, currentY);
                    break;
                case 'C':
                    {
                        var x1 = offsetX + cursor.Number();
                        var y1 = offsetY + cursor.Number();
                        var x2 = offsetX + cursor.Number();
                        var y2 = offsetY + cursor.Number();
                        var x = offsetX + cursor.Number();
                        var y = offsetY + cursor.Number();
                        path.CurveTo(x1, y1, x2, y2, x, y);
                        controlX = x2;
                        controlY = y2;
                        currentX = x;
                        currentY = y;
                        break;
                    }

                case 'S':
                    {
                        // The first control point is the reflection of the previous second control point
                        var smooth = previous is 'C' or 'S';
                        var x1 = smooth ? (2 * currentX) - controlX : currentX;
                        var y1 = smooth ? (2 * currentY) - controlY : currentY;
                        var x2 = offsetX + cursor.Number();
                        var y2 = offsetY + cursor.Number();
                        var x = offsetX + cursor.Number();
                        var y = offsetY + cursor.Number();
                        path.CurveTo(x1, y1, x2, y2, x, y);
                        controlX = x2;
                        controlY = y2;
                        currentX = x;
                        currentY = y;
                        break;
                    }

                case 'Q':
                    {
                        var qx = offsetX + cursor.Number();
                        var qy = offsetY + cursor.Number();
                        var x = offsetX + cursor.Number();
                        var y = offsetY + cursor.Number();
                        QuadraticTo(path, currentX, currentY, qx, qy, x, y);
                        controlX = qx;
                        controlY = qy;
                        currentX = x;
                        currentY = y;
                        break;
                    }

                case 'T':
                    {
                        var smooth = previous is 'Q' or 'T';
                        var qx = smooth ? (2 * currentX) - controlX : currentX;
                        var qy = smooth ? (2 * currentY) - controlY : currentY;
                        var x = offsetX + cursor.Number();
                        var y = offsetY + cursor.Number();
                        QuadraticTo(path, currentX, currentY, qx, qy, x, y);
                        controlX = qx;
                        controlY = qy;
                        currentX = x;
                        currentY = y;
                        break;
                    }

                case 'A':
                    {
                        var rx = cursor.Number();
                        var ry = cursor.Number();
                        var rotation = cursor.Number();
                        var large = cursor.Flag();
                        var sweep = cursor.Flag();
                        var x = offsetX + cursor.Number();
                        var y = offsetY + cursor.Number();
                        var curves = ArcTo(path, currentX, currentY, rx, ry, rotation, large, sweep, x, y);
                        path.JoinLast(curves);
                        budget -= Math.Max(0, curves - 1);
                        currentX = x;
                        currentY = y;
                        break;
                    }

                case 'Z':
                    path.Close();
                    currentX = startX;
                    currentY = startY;
                    break;
                default:
                    throw new SvgUnsupportedException($"the path command '{command}' is not understood");
            }

            previous = char.ToUpperInvariant(command);
        }

        return path;
    }

    /// <summary>
    ///     Adds a quadratic curve as the cubic curve that draws exactly the same shape.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="x0">The x coordinate of the start.</param>
    /// <param name="y0">The y coordinate of the start.</param>
    /// <param name="qx">The x coordinate of the control point.</param>
    /// <param name="qy">The y coordinate of the control point.</param>
    /// <param name="x">The x coordinate of the end.</param>
    /// <param name="y">The y coordinate of the end.</param>
    private static void QuadraticTo(PathData path, double x0, double y0, double qx, double qy, double x, double y) =>
        path.CurveTo(
            x0 + (2.0 / 3.0 * (qx - x0)),
            y0 + (2.0 / 3.0 * (qy - y0)),
            x + (2.0 / 3.0 * (qx - x)),
            y + (2.0 / 3.0 * (qy - y)),
            x,
            y);

    /// <summary>
    ///     Adds an elliptical arc as cubic curves, with the conversion that CanvasNet draws the same arc with.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="x0">The x coordinate of the start.</param>
    /// <param name="y0">The y coordinate of the start.</param>
    /// <param name="rx">The horizontal radius.</param>
    /// <param name="ry">The vertical radius.</param>
    /// <param name="rotation">The rotation of the ellipse in degrees.</param>
    /// <param name="large">The large-arc flag.</param>
    /// <param name="sweep">The sweep flag.</param>
    /// <param name="x">The x coordinate of the end.</param>
    /// <param name="y">The y coordinate of the end.</param>
    /// <returns>The number of cubic curves added (none for an arc that draws nothing).</returns>
    private static int ArcTo(PathData path, double x0, double y0, double rx, double ry, double rotation, bool large, bool sweep, double x, double y)
    {
        var curves = new List<(Vector2, Vector2, Vector2)>();
        SvgArcConverter.ToBeziers(
            new Vector2((float)x0, (float)y0),
            new Vector2((float)rx, (float)ry),
            (float)rotation,
            large,
            sweep,
            new Vector2((float)x, (float)y),
            curves);
        foreach (var (control1, control2, end) in curves)
        {
            path.CurveTo(control1.X, control1.Y, control2.X, control2.Y, end.X, end.Y);
        }

        // An arc that the converter drops (start and end alike) draws nothing, and the current point stays where it is
        return curves.Count;
    }

    /// <summary>
    ///     Reads the numbers and flags of path data one at a time.
    /// </summary>
    private sealed class PathCursor
    {
        /// <summary>
        ///     The path data.
        /// </summary>
        private readonly string _data;

        /// <summary>
        ///     The position of the next character.
        /// </summary>
        private int _position;

        /// <summary>
        ///     Initializes a new instance of the <see cref="PathCursor"/> class.
        /// </summary>
        /// <param name="data">The path data.</param>
        public PathCursor(string data) => _data = data;

        /// <summary>
        ///     Gets a value indicating whether all characters were read.
        /// </summary>
        public bool AtEnd => _position >= _data.Length;

        /// <summary>
        ///     Gets the next character without reading it.
        /// </summary>
        public char Peek => _data[_position];

        /// <summary>
        ///     Reads the next character.
        /// </summary>
        /// <returns>The character.</returns>
        public char Next() => _data[_position++];

        /// <summary>
        ///     Skips white space and commas.
        /// </summary>
        public void SkipSeparators()
        {
            while (_position < _data.Length && (char.IsWhiteSpace(_data[_position]) || _data[_position] == ','))
            {
                _position++;
            }
        }

        /// <summary>
        ///     Reads a number: a sign, digits with an optional point, and an optional exponent.
        /// </summary>
        /// <returns>The finite value.</returns>
        /// <exception cref="SvgUnsupportedException">Thrown when no number follows.</exception>
        public double Number()
        {
            SkipSeparators();
            var start = _position;
            if (_position < _data.Length && _data[_position] is '+' or '-')
            {
                _position++;
            }

            var digits = 0;
            while (_position < _data.Length && char.IsAsciiDigit(_data[_position]))
            {
                _position++;
                digits++;
            }

            if (_position < _data.Length && _data[_position] == '.')
            {
                _position++;
                while (_position < _data.Length && char.IsAsciiDigit(_data[_position]))
                {
                    _position++;
                    digits++;
                }
            }

            if (digits > 0 && _position < _data.Length && _data[_position] is 'e' or 'E')
            {
                // An exponent only counts when digits follow it (the letters e and E are not commands)
                var save = _position;
                _position++;
                if (_position < _data.Length && _data[_position] is '+' or '-')
                {
                    _position++;
                }

                if (_position < _data.Length && char.IsAsciiDigit(_data[_position]))
                {
                    while (_position < _data.Length && char.IsAsciiDigit(_data[_position]))
                    {
                        _position++;
                    }
                }
                else
                {
                    _position = save;
                }
            }

            if (digits == 0
                || !double.TryParse(_data.AsSpan(start, _position - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                || !double.IsFinite(value))
            {
                throw new SvgUnsupportedException("the path data is not well formed");
            }

            return value;
        }

        /// <summary>
        ///     Reads an arc flag: a single 0 or 1, which may be written without a separator.
        /// </summary>
        /// <returns>The flag.</returns>
        /// <exception cref="SvgUnsupportedException">Thrown when the next character is not 0 or 1.</exception>
        public bool Flag()
        {
            SkipSeparators();
            if (_position < _data.Length && _data[_position] is '0' or '1')
            {
                return _data[_position++] == '1';
            }

            throw new SvgUnsupportedException("the path data is not well formed");
        }
    }
}
