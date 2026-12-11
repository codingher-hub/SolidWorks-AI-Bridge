using System;
using System.Collections.Generic;

namespace SwAiAddin
{
    internal sealed class SpurGearGeometry
    {
        public double PitchRadiusMm { get; set; }
        public double BaseRadiusMm { get; set; }
        public double OutsideRadiusMm { get; set; }
        public double RootRadiusMm { get; set; }
        public int MinimumTeethWithoutUndercut { get; set; }
        public List<double[]> OutlinePointsMm { get; set; }
    }

    internal static class SpurGearGeometryBuilder
    {
        private const int InvoluteSegments = 14;
        private const int TipArcSegments = 4;
        private const int RootArcSegments = 5;

        public static SpurGearGeometry Build(CreateSpurGearRequest request)
        {
            var dimensions = ComputeDimensions(request);
            ValidateDimensions(dimensions);
            var points = BuildOutline(request.teeth, dimensions);
            return new SpurGearGeometry
            {
                PitchRadiusMm = dimensions.PitchRadiusMm,
                BaseRadiusMm = dimensions.BaseRadiusMm,
                OutsideRadiusMm = dimensions.OutsideRadiusMm,
                RootRadiusMm = dimensions.RootRadiusMm,
                MinimumTeethWithoutUndercut =
                    (int)Math.Ceiling(2.0 / Math.Pow(Math.Sin(dimensions.PressureAngleRad), 2.0)),
                OutlinePointsMm = points
            };
        }

        private sealed class GearDimensions
        {
            public double PressureAngleRad { get; set; }
            public double PitchRadiusMm { get; set; }
            public double BaseRadiusMm { get; set; }
            public double OutsideRadiusMm { get; set; }
            public double RootRadiusMm { get; set; }
            public double PitchAngle { get; set; }
            public double BaseHalfAngle { get; set; }
            public double StartRadiusMm { get; set; }
            public double StartParameter { get; set; }
            public double TipParameter { get; set; }
            public double StartHalfAngle { get; set; }
            public double TipHalfAngle { get; set; }
        }

        private static GearDimensions ComputeDimensions(CreateSpurGearRequest request)
        {
            var pressureAngleRad = request.pressure_angle_deg * Math.PI / 180.0;
            var pitchRadiusMm = request.module_mm * request.teeth / 2.0;
            var baseRadiusMm = pitchRadiusMm * Math.Cos(pressureAngleRad);
            var outsideRadiusMm = pitchRadiusMm + request.module_mm;
            var rootRadiusMm = pitchRadiusMm - 1.25 * request.module_mm;
            var pitchAngle = 2.0 * Math.PI / request.teeth;
            var baseHalfAngle = Math.PI / (2.0 * request.teeth) +
                Math.Tan(pressureAngleRad) - pressureAngleRad;
            var startRadiusMm = Math.Max(rootRadiusMm, baseRadiusMm);
            var startParameter = Math.Sqrt(Math.Max(
                0.0,
                Math.Pow(startRadiusMm / baseRadiusMm, 2.0) - 1.0));
            var tipParameter = Math.Sqrt(Math.Max(
                0.0,
                Math.Pow(outsideRadiusMm / baseRadiusMm, 2.0) - 1.0));
            return new GearDimensions
            {
                PressureAngleRad = pressureAngleRad,
                PitchRadiusMm = pitchRadiusMm,
                BaseRadiusMm = baseRadiusMm,
                OutsideRadiusMm = outsideRadiusMm,
                RootRadiusMm = rootRadiusMm,
                PitchAngle = pitchAngle,
                BaseHalfAngle = baseHalfAngle,
                StartRadiusMm = startRadiusMm,
                StartParameter = startParameter,
                TipParameter = tipParameter,
                StartHalfAngle = baseHalfAngle - InvoluteAngle(startParameter),
                TipHalfAngle = baseHalfAngle - InvoluteAngle(tipParameter)
            };
        }

        private static void ValidateDimensions(GearDimensions dimensions)
        {
            if (dimensions.TipHalfAngle <= 0.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "当前参数的齿顶厚度为零，无法创建标准直齿轮。",
                    "tip_half_angle=" + dimensions.TipHalfAngle,
                    400);
            }

            if (dimensions.PitchAngle - 2.0 * dimensions.StartHalfAngle <= 0.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "当前参数的相邻齿根轮廓相交，无法创建标准直齿轮。",
                    "pitch_angle=" + dimensions.PitchAngle,
                    400);
            }
        }

        private static List<double[]> BuildOutline(int teeth, GearDimensions dimensions)
        {
            var points = new List<double[]>();
            for (var toothIndex = 0; toothIndex < teeth; toothIndex++)
            {
                AppendTooth(points, toothIndex * dimensions.PitchAngle, dimensions);
            }

            return points;
        }

        private static void AppendTooth(
            List<double[]> points,
            double center,
            GearDimensions dimensions)
        {
            var leftStartAngle = center - dimensions.StartHalfAngle;
            var rightStartAngle = center + dimensions.StartHalfAngle;
            if (dimensions.RootRadiusMm < dimensions.StartRadiusMm)
            {
                AppendUnique(points, Polar(dimensions.RootRadiusMm, leftStartAngle));
            }

            AppendInvolute(points, center, dimensions, false);
            AppendArcPoints(
                points,
                dimensions.OutsideRadiusMm,
                center - dimensions.TipHalfAngle,
                center + dimensions.TipHalfAngle,
                TipArcSegments);
            AppendInvolute(points, center, dimensions, true);
            if (dimensions.RootRadiusMm < dimensions.StartRadiusMm)
            {
                AppendUnique(points, Polar(dimensions.RootRadiusMm, rightStartAngle));
            }

            AppendArcPoints(
                points,
                dimensions.RootRadiusMm,
                rightStartAngle,
                center + dimensions.PitchAngle - dimensions.StartHalfAngle,
                RootArcSegments);
        }

        private static void AppendInvolute(
            List<double[]> points,
            double center,
            GearDimensions dimensions,
            bool reverse)
        {
            for (var index = 0; index <= InvoluteSegments; index++)
            {
                var segment = reverse ? InvoluteSegments - index : index;
                var parameter = dimensions.StartParameter +
                    (dimensions.TipParameter - dimensions.StartParameter) *
                    segment / InvoluteSegments;
                var radiusMm = dimensions.BaseRadiusMm * Math.Sqrt(1.0 + parameter * parameter);
                var halfAngle = dimensions.BaseHalfAngle - InvoluteAngle(parameter);
                AppendUnique(
                    points,
                    Polar(radiusMm, reverse ? center + halfAngle : center - halfAngle));
            }
        }

        private static double InvoluteAngle(double parameter)
        {
            return parameter - Math.Atan(parameter);
        }

        private static double[] Polar(double radiusMm, double angleRad)
        {
            return new[] { radiusMm * Math.Cos(angleRad), radiusMm * Math.Sin(angleRad) };
        }

        private static void AppendArcPoints(
            List<double[]> points,
            double radiusMm,
            double startAngle,
            double endAngle,
            int segments)
        {
            for (var index = 1; index < segments; index++)
            {
                AppendUnique(points, Polar(radiusMm, startAngle + (endAngle - startAngle) * index / segments));
            }
        }

        private static void AppendUnique(List<double[]> points, double[] point)
        {
            if (points.Count > 0)
            {
                var previous = points[points.Count - 1];
                var distance = Math.Sqrt(
                    Math.Pow(previous[0] - point[0], 2.0) + Math.Pow(previous[1] - point[1], 2.0));
                if (distance <= 0.000000001)
                {
                    return;
                }
            }

            points.Add(point);
        }
    }
}
