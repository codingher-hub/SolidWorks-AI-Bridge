using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        private const int MaximumTessellationSamplesPerFace = 24000;

        public object CheckModelRules(CheckModelRulesRequest request)
        {
            RulesGuard(request);
            var doc = RequirePartDocument();
            var body = ((IPartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) as object[] ?? new object[0];
            var faces = new List<RuleFace>();
            foreach (var item in body)
            {
                var partBody = item as IBody2;
                var objects = partBody == null ? null : partBody.GetFaces() as object[];
                if (objects == null)
                {
                    continue;
                }
                foreach (var objectFace in objects)
                {
                    var face = objectFace as IFace2;
                    if (face != null)
                    {
                        var id = face.GetFaceId();
                        if (id >= 0)
                        {
                            faces.Add(new RuleFace(face, id));
                        }
                    }
                }
            }
            return EvaluateModelRules(doc, faces, request);
        }

        private static void RulesGuard(CheckModelRulesRequest request)
        {
            if (request == null)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请提供规则参数。", "request is null", 400);
            }
            ValidationFinite(request.minimum_wall_mm, "minimum_wall_mm");
            ValidationFinite(request.minimum_hole_diameter_mm, "minimum_hole_diameter_mm");
            ValidationFinite(request.minimum_edge_distance_mm, "minimum_edge_distance_mm");
            if (request.minimum_wall_mm < 0.0 || request.minimum_hole_diameter_mm < 0.0 || request.minimum_edge_distance_mm < 0.0)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "规则阈值不能为负。", "thresholds must be non-negative", 400);
            }
            if (request.minimum_wall_mm == 0.0 && request.minimum_hole_diameter_mm == 0.0 && request.minimum_edge_distance_mm == 0.0)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "至少提供一个大于 0 的规则。", "all thresholds are zero", 400);
            }
            if (request.max_findings < 1 || request.max_findings > 500)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "max_findings 必须在 1 到 500 之间。", "max_findings", 400);
            }
        }

        private static Dictionary<string, object> EvaluateModelRules(IModelDoc2 doc, List<RuleFace> faces, CheckModelRulesRequest request)
        {
            var findings = new List<RuleFinding>();
            var checks = new List<Dictionary<string, object>>();
            if (request.minimum_wall_mm > 0.0)
            {
                checks.Add(CheckWallThickness(faces, request, findings));
            }
            if (request.minimum_hole_diameter_mm > 0.0)
            {
                checks.Add(CheckHoleDiameter(doc, faces, request, findings));
            }
            if (request.minimum_edge_distance_mm > 0.0)
            {
                checks.Add(CheckEdgeDistance(doc, faces, request, findings));
            }
            var limited = findings.Take(request.max_findings).ToList();
            return new Dictionary<string, object>
            {
                { "document_title", doc == null ? null : doc.GetTitle() },
                { "scope", "part_solid_bodies" },
                { "coordinate_system", "model_global_mm" },
                { "findings", limited },
                { "checks", checks },
                { "finding_count", limited.Count },
                { "truncated", findings.Count > limited.Count },
                { "certification", "none" },
                { "editable_fields_modified", false },
                { "disclaimer", "仅按当前实体几何与所给阈值检查，不代表加工认证；unknown 项不能作为通过结论。" }
            };
        }

        private sealed class RuleFace
        {
            public RuleFace(IFace2 face, int id)
            {
                Face = face;
                Id = id;
                Surface = face.GetSurface() as ISurface;
            }

            public IFace2 Face { get; }
            public int Id { get; }
            public ISurface Surface { get; }
        }

        private sealed class RuleFinding
        {
            public string Rule { get; set; }
            public string Status { get; set; }
            public double Threshold { get; set; }
            public int FaceId { get; set; }
            public double Measured { get; set; }
            public string Detail { get; set; }
            public string Evidence { get; set; }
            public int? MeasuredFaceId { get; set; }
        }

        private static Dictionary<string, object> CheckWallThickness(List<RuleFace> faces, CheckModelRulesRequest request, List<RuleFinding> findings)
        {
            var pairs = new List<RuleWallPair>();
            for (var first = 0; first < faces.Count; first++)
            {
                for (var second = first + 1; second < faces.Count; second++)
                {
                    pairs.Add(new RuleWallPair(first, second));
                }
            }
            var skipped = 0;
            foreach (var pair in pairs)
            {
                var a = faces[pair.First];
                var b = faces[pair.Second];
                if (a.Surface == null || b.Surface == null)
                {
                    skipped++;
                    continue;
                }
                var samplesA = ReadTriangleSamples(a.Face, out var truncatedA);
                var samplesB = ReadTriangleSamples(b.Face, out var truncatedB);
                if ((truncatedA || truncatedB) && samplesA.Count > 0 && samplesB.Count > 0)
                {
                    skipped++;
                    continue;
                }
                if (samplesA.Count == 0 || samplesB.Count == 0)
                {
                    skipped++;
                    continue;
                }
                var cross = Math.Min(samplesA.Count, samplesB.Count);
                var strideA = Math.Max(1, samplesA.Count / cross);
                var strideB = Math.Max(1, samplesB.Count / cross);
                var included = Math.Min(cross, Math.Max(1, ((samplesA.Count + strideA - 1) / strideA)));
                included = Math.Min(included, Math.Max(1, ((samplesB.Count + strideB - 1) / strideB)));
                var best = -1.0;
                var considered = 0;
                for (var i = 0; i < included; i++)
                {
                    var start = samplesA[(i * strideA) % samplesA.Count];
                    var target = samplesB[(i * strideB) % samplesB.Count];
                    var forward = RuleProjectedDistance(a.Face, start, b.Face, target);
                    var backward = RuleProjectedDistance(b.Face, target, a.Face, start);
                    var candidate = Math.Min(forward, backward);
                    if (!double.IsInfinity(candidate) && candidate >= 0.0)
                    {
                        considered++;
                        if (best < 0.0 || candidate < best)
                        {
                            best = candidate;
                        }
                    }
                }
                if (considered < included / 2 || best < 0.0)
                {
                    skipped++;
                    continue;
                }
                if (best >= request.minimum_wall_mm)
                {
                    continue;
                }
                if (samplesA.Count == 3 && samplesB.Count == 3)
                {
                    findings.Add(new RuleFinding
                    {
                        Rule = "minimum_wall_mm", FaceId = a.Id, Threshold = request.minimum_wall_mm,
                        Measured = Round(best), Status = "review_required_sampled",
                        Detail = "两个平面三角片远点的近似距离小于阈值；仅为提示，不能排除障碍或确认实际壁厚，请在 SolidWorks 中测量。",
                        Evidence = "face_id=" + a.Id + ", opposite_face_id=" + b.Id + ", nearest_sampled_projection_pairs=" + considered
                    });
                }
                else
                {
                    findings.Add(new RuleFinding
                    {
                        Rule = "minimum_wall_mm", FaceId = a.Id, Threshold = request.minimum_wall_mm,
                        Measured = Round(best), Status = "unknown", MeasuredFaceId = b.Id,
                        Detail = "仅采样的表面互距低于阈值，无法判定局部壁厚，请在 SolidWorks 中测量。",
                        Evidence = "face_id=" + a.Id + ", adjacent_face_id=" + b.Id + ", approximate_sampled_surface_distance_mm=" + Round(best)
                    });
                }
            }
            var unknown = skipped > 0;
            return new Dictionary<string, object>
            {
                { "rule", "minimum_wall_mm" },
                { "status", skipped > 0 || findings.Any(item => item.Rule == "minimum_wall_mm" && item.Status == "unknown") ? "unknown" : "sampled_review_only" },
                { "pass_confirmed", false },
                { "scope", "两两实体面近似面间距，不计算全局有效壁厚。" },
                { "completed_pairs", pairs.Count - skipped },
                { "skipped_pairs", skipped },
                { "method", "只在三角网格不截断时进行真实面采样和双面投影；小面和加密面不确定；不能确认壁厚合格。" },
                { "accuracy_limitation", "近似面距离仅用于复核提示，无法捕获未采样的局部最薄处；不能视作孔壁或认证结论。" }
            };
        }

        private sealed class RuleWallPair
        {
            public RuleWallPair(int first, int second)
            {
                First = first;
                Second = second;
            }

            public int First { get; }
            public int Second { get; }
        }

        private static List<double[]> ReadTriangleSamples(IFace2 face, out bool truncated)
        {
            truncated = false;
            var raw = face.GetTessTriangles(false) as float[];
            if (raw == null || raw.Length < 9 || raw.Length % 9 != 0)
            {
                return new List<double[]>();
            }
            var count = raw.Length / 9;
            if (count > MaximumTessellationSamplesPerFace)
            {
                truncated = true;
                return new List<double[]>();
            }
            var samples = new List<double[]>(raw.Length / 3);
            for (var point = 0; point < raw.Length; point += 3)
            {
                var x = raw[point];
                var y = raw[point + 1];
                var z = raw[point + 2];
                if (!float.IsNaN(x) && !float.IsInfinity(x) &&
                    !float.IsNaN(y) && !float.IsInfinity(y) &&
                    !float.IsNaN(z) && !float.IsInfinity(z))
                {
                    samples.Add(new[] { x * MToMm, y * MToMm, z * MToMm });
                }
                else
                {
                    return new List<double[]>();
                }
            }
            return samples;
        }

        private static double RuleProjectedDistance(IFace2 source, double[] sourcePoint, IFace2 target, double[] targetPoint)
        {
            double[] projectedArray = null;
            double[] reverseArray = null;
            if (source != null && targetPoint != null && targetPoint.Length >= 3)
            {
                projectedArray = source.GetClosestPointOn(targetPoint[0] * MmToM, targetPoint[1] * MmToM, targetPoint[2] * MmToM) as double[];
            }
            if (target != null && sourcePoint != null && sourcePoint.Length >= 3)
            {
                reverseArray = target.GetClosestPointOn(sourcePoint[0] * MmToM, sourcePoint[1] * MmToM, sourcePoint[2] * MmToM) as double[];
            }
            var forwardDistance = projectedArray != null && projectedArray.Length >= 3
                ? RuleDistanceBetween(new[] { projectedArray[0] * MToMm, projectedArray[1] * MToMm, projectedArray[2] * MToMm }, sourcePoint)
                : double.PositiveInfinity;
            var backwardDistance = reverseArray != null && reverseArray.Length >= 3
                ? RuleDistanceBetween(new[] { reverseArray[0] * MToMm, reverseArray[1] * MToMm, reverseArray[2] * MToMm }, targetPoint)
                : double.PositiveInfinity;
            return Math.Min(forwardDistance, backwardDistance);
        }

        private static double RuleDistanceBetween(double[] first, double[] second)
        {
            if (first == null || second == null || first.Length < 3 || second.Length < 3)
            {
                return double.PositiveInfinity;
            }
            var dx = first[0] - second[0];
            var dy = first[1] - second[1];
            var dz = first[2] - second[2];
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static Dictionary<string, object> CheckHoleDiameter(IModelDoc2 doc, List<RuleFace> faces, CheckModelRulesRequest request, List<RuleFinding> findings)
        {
            var completed = 0;
            var skipped = 0;
            var checkedFaces = new HashSet<int>();
            foreach (var item in faces)
            {
                if (item.Surface == null || !item.Surface.IsCylinder())
                {
                    continue;
                }
                if (!checkedFaces.Add(item.Id))
                {
                    continue;
                }
                var edgeObjects = item.Face.GetEdges() as object[];
                if (edgeObjects == null)
                {
                    skipped++;
                    continue;
                }
                var diameters = new List<double>();
                foreach (var edgeObject in edgeObjects)
                {
                    var edge = edgeObject as IEdge;
                    var curve = edge == null ? null : edge.GetCurve() as ICurve;
                    if (curve == null || !curve.IsCircle())
                    {
                        continue;
                    }
                    var parameters = curve.CircleParams as double[];
                    if (parameters == null || parameters.Length < 7 || parameters[6] <= 0.0)
                    {
                        continue;
                    }
                    diameters.Add(parameters[6] * 2.0 * MToMm);
                }
                if (diameters.Count == 0)
                {
                    skipped++;
                    continue;
                }
                completed++;
                var smallest = diameters.Min();
                if (smallest < request.minimum_hole_diameter_mm)
                {
                    findings.Add(new RuleFinding
                    {
                        Rule = "minimum_hole_diameter_mm", FaceId = item.Id,
                        Threshold = request.minimum_hole_diameter_mm, Measured = Round(smallest), Status = "violation",
                        Detail = "圆柱面圆周边界测得的最小直径低于阈值。",
                        Evidence = "SolidWorks circular boundary curve radius; face_id=" + item.Id
                    });
                }
            }
            return new Dictionary<string, object>
            {
                { "rule", "minimum_hole_diameter_mm" },
                { "status", skipped > 0 ? "partially_checked" : "checked" },
                { "completed_cylinders", completed }, { "skipped_cylinders", skipped },
                { "method", "按带可读圆形边界的真实圆柱面检查，包含非孔圆柱，不能识别封闭无圆边孔或螺纹牙底。" },
                { "accuracy_limitation", "孔圆柱边只描述该几何圆柱，不等于加工公差或钻孔余量。" }
            };
        }

        private static Dictionary<string, object> CheckEdgeDistance(IModelDoc2 doc, List<RuleFace> faces, CheckModelRulesRequest request, List<RuleFinding> findings)
        {
            var measured = 0;
            var skipped = 0;
            var findingsBefore = findings.Count;
            foreach (var holeFace in faces)
            {
                if (holeFace.Surface == null || !holeFace.Surface.IsCylinder())
                {
                    continue;
                }
                var cylinder = holeFace.Surface.CylinderParams as double[];
                if (cylinder == null || cylinder.Length < 7 || cylinder[6] <= 0.0)
                {
                    skipped++;
                    continue;
                }
                var nearest = double.PositiveInfinity;
                var nearestFaceId = -1;
                var reliable = true;
                foreach (var boundary in faces)
                {
                    if (boundary.Id == holeFace.Id || boundary.Surface == null || !boundary.Surface.IsPlane())
                    {
                        continue;
                    }
                    var samples = ReadTriangleSamples(boundary.Face, out var truncated);
                    if (samples.Count == 0 || truncated)
                    {
                        reliable = false;
                        continue;
                    }
                    foreach (var point in samples)
                    {
                        var pointMeters = new[] { point[0] * MmToM, point[1] * MmToM, point[2] * MmToM };
                        var raw = holeFace.Face.GetClosestPointOn(pointMeters[0], pointMeters[1], pointMeters[2]) as double[];
                        if (raw == null || raw.Length < 3)
                        {
                            reliable = false;
                            continue;
                        }
                        var distance = (Math.Sqrt((point[0] - raw[0] * MToMm) * (point[0] - raw[0] * MToMm) +
                            (point[1] - raw[1] * MToMm) * (point[1] - raw[1] * MToMm) +
                            (point[2] - raw[2] * MToMm) * (point[2] - raw[2] * MToMm))) - cylinder[6] * MToMm;
                        if (distance > 0.001 && distance < nearest)
                        {
                            nearest = distance;
                            nearestFaceId = boundary.Id;
                        }
                    }
                }
                if (!reliable || double.IsInfinity(nearest) || nearest <= 0.0)
                {
                    skipped++;
                    continue;
                }
                measured++;
                if (nearest < request.minimum_edge_distance_mm)
                {
                    findings.Add(new RuleFinding
                    {
                        Rule = "minimum_edge_distance_mm", FaceId = holeFace.Id, Threshold = request.minimum_edge_distance_mm,
                        Measured = Round(nearest), Status = "likely_violation",
                        Detail = "孔柱面到相邻平面采样边界的距离小于阈值，请确认是否是目标外缘。",
                        Evidence = "cylindrical_face_id=" + holeFace.Id + ", sampled_planar_face_id=" + nearestFaceId
                    });
                }
            }
            return new Dictionary<string, object>
            {
                { "rule", "minimum_edge_distance_mm" },
                { "status", skipped > 0 ? "partially_checked" : findings.Count > findingsBefore ? "review_required" : "checked" },
                { "completed_holes", measured }, { "skipped_holes", skipped },
                { "method", "真实圆柱面/平面三角网格与 SolidWorks 最近点计算，扣减圆柱半径得到估计孔边距。" },
                { "accuracy_limitation", "为采样估计，不是孔心到零件外包络的解析最近距离，也不能确保螺纹和沉头孔全部通过。" }
            };
        }

    }
}
