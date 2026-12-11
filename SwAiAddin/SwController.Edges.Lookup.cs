using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        private static EdgeInfo BuildEdgeInfo(IEdge edge, int edgeId, int bodyId)
        {
            var info = new EdgeInfo
            {
                edge_id = edgeId,
                body_id = bodyId,
                curve_type = "unknown",
                is_line = false,
                is_closed = false,
                length_mm = 0.0,
                adjacent_face_count = CountAdjacentFaces(edge),
                center_source = "curve_evaluation"
            };

            var curve = edge.GetCurve() as ICurve;
            if (curve == null)
            {
                return info;
            }

            ApplyCurveType(info, curve);
            ApplyCurveGeometry(info, curve);
            ApplyLineDirection(info, curve);
            return info;
        }

        private static void ApplyCurveType(EdgeInfo info, ICurve curve)
        {
            if (curve.IsLine())
            {
                info.curve_type = "line";
                info.is_line = true;
            }
            else if (curve.IsCircle())
            {
                info.curve_type = "circle";
            }
            else if (curve.IsEllipse())
            {
                info.curve_type = "ellipse";
            }
            else if (curve.IsBcurve())
            {
                info.curve_type = "bcurve";
            }
            else
            {
                info.curve_type = "other";
            }
        }

        private static void ApplyCurveGeometry(EdgeInfo info, ICurve curve)
        {
            var startParam = 0.0;
            var endParam = 1.0;
            var isClosed = false;
            var isPeriodic = false;
            curve.GetEndParams(out startParam, out endParam, out isClosed, out isPeriodic);
            info.is_closed = isClosed;
            info.start_mm = ToPointMm(curve.Evaluate(startParam) as double[]);
            info.end_mm = ToPointMm(curve.Evaluate(endParam) as double[]);
            info.midpoint_mm = ToPointMm(curve.Evaluate((startParam + endParam) / 2.0) as double[]);
            info.length_mm = Round(Math.Max(0.0, curve.GetLength2(startParam, endParam)) * MToMm);
        }

        private static void ApplyLineDirection(EdgeInfo info, ICurve curve)
        {
            if (!info.is_line || info.start_mm == null || info.end_mm == null)
            {
                return;
            }

            var dx = info.end_mm[0] - info.start_mm[0];
            var dy = info.end_mm[1] - info.start_mm[1];
            var dz = info.end_mm[2] - info.start_mm[2];
            var length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length > 0.0)
            {
                info.direction = new[]
                {
                    Round(dx / length),
                    Round(dy / length),
                    Round(dz / length)
                };
            }
        }

    }
}
