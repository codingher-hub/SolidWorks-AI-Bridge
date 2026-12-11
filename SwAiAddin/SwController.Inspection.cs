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
        public object InspectModel(InspectModelRequest request)
        {
            ValidatePositive(request.density_kg_m3, "density_kg_m3");
            var doc = RequirePartDocument();
            var bodies = ((IPartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            var summary = CollectModelSummary(bodies, request.density_kg_m3);
            return BuildInspectModelResult(doc, request, summary);
        }

        private sealed class ModelSummary
        {
            public List<Dictionary<string, object>> Bodies { get; } =
                new List<Dictionary<string, object>>();
            public int FaceCount { get; set; }
            public double Volume { get; set; }
            public double Area { get; set; }
            public double Mass { get; set; }
            public double[] Box { get; set; }
        }

        private static ModelSummary CollectModelSummary(object[] bodies, double density)
        {
            var summary = new ModelSummary();
            if (bodies == null)
            {
                return summary;
            }

            var bodyId = 1;
            foreach (var bodyObject in bodies)
            {
                var body = bodyObject as IBody2;
                if (body != null)
                {
                    AddBodySummary(body, bodyId, density, summary);
                    bodyId++;
                }
            }

            return summary;
        }

        private static void AddBodySummary(
            IBody2 body,
            int bodyId,
            double density,
            ModelSummary summary)
        {
            var box = body.GetBodyBox() as double[];
            var properties = body.GetMassProperties(density) as double[];
            var bodyFaces = body.GetFaces() as object[];
            var faceCount = bodyFaces == null ? 0 : bodyFaces.Length;
            var volume = properties != null && properties.Length > 3 ? properties[3] : 0.0;
            var area = properties != null && properties.Length > 4 ? properties[4] : 0.0;
            var mass = properties != null && properties.Length > 5 ? properties[5] : 0.0;
            summary.FaceCount += faceCount;
            summary.Volume += volume;
            summary.Area += area;
            summary.Mass += mass;
            if (box != null && box.Length >= 6)
            {
                summary.Box = MergeBox(summary.Box, box);
            }

            summary.Bodies.Add(new Dictionary<string, object>
            {
                { "body_id", bodyId },
                { "face_count", faceCount },
                { "volume_mm3", Round(volume * 1e9) },
                { "surface_area_mm2", Round(area * 1e6) },
                { "mass_kg", Round(mass) },
                { "box_min_mm", box == null ? null : new[] { Round(box[0] * MToMm), Round(box[1] * MToMm), Round(box[2] * MToMm) } },
                { "box_max_mm", box == null ? null : new[] { Round(box[3] * MToMm), Round(box[4] * MToMm), Round(box[5] * MToMm) } }
            });
        }

        private static Dictionary<string, object> BuildInspectModelResult(
            IModelDoc2 doc,
            InspectModelRequest request,
            ModelSummary summary)
        {
            return new Dictionary<string, object>
            {
                { "document_title", doc.GetTitle() },
                { "body_count", summary.Bodies.Count },
                { "face_count", summary.FaceCount },
                { "total_volume_mm3", Round(summary.Volume * 1e9) },
                { "surface_area_mm2", Round(summary.Area * 1e6) },
                { "mass_kg", Round(summary.Mass) },
                { "density_kg_m3", request.density_kg_m3 },
                { "bounding_box_min_mm", summary.Box == null ? null : new[] { Round(summary.Box[0] * MToMm), Round(summary.Box[1] * MToMm), Round(summary.Box[2] * MToMm) } },
                { "bounding_box_max_mm", summary.Box == null ? null : new[] { Round(summary.Box[3] * MToMm), Round(summary.Box[4] * MToMm), Round(summary.Box[5] * MToMm) } },
                { "bodies", summary.Bodies }
            };
        }

        public object InspectFaces()
        {
            var doc = RequirePartDocument();
            InvalidateFaceCache(false);
            _faceCacheDocumentKey = DocumentKey(doc);
            var bodies = ((IPartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            var faces = new List<FaceInfo>();
            var faceId = 1;
            var bodyId = 1;
            if (bodies != null)
            {
                foreach (var bodyObject in bodies)
                {
                    var body = bodyObject as IBody2;
                    if (body != null)
                    {
                        CollectBodyFaces(body, bodyId, ref faceId, faces);
                    }

                    bodyId++;
                }
            }

            return new Dictionary<string, object>
            {
                { "document_title", doc.GetTitle() },
                { "total_faces", faces.Count },
                { "faces", faces }
            };
        }

        private void CollectBodyFaces(
            IBody2 body,
            int bodyId,
            ref int faceId,
            List<FaceInfo> faces)
        {
            var faceObjects = body.GetFaces() as object[];
            if (faceObjects == null)
            {
                return;
            }

            foreach (var faceObject in faceObjects)
            {
                var face = faceObject as IFace2;
                if (face != null)
                {
                    var info = BuildFaceInfo(face, faceId, bodyId);
                    if (info != null)
                    {
                        _faceCache[faceId] = face;
                        faces.Add(info);
                        faceId++;
                    }
                }
            }
        }

        private static FaceInfo BuildFaceInfo(IFace2 face, int faceId, int bodyId)
        {
            var surface = face.GetSurface() as ISurface;
            var normal = face.Normal as double[];
            var box = face.GetBox() as double[];
            if (normal == null || normal.Length < 3 || box == null || box.Length < 6)
            {
                return null;
            }

            return new FaceInfo
            {
                face_id = faceId,
                body_id = bodyId,
                is_planar = surface != null && surface.IsPlane(),
                area_mm2 = Round(face.GetArea() * M2ToMm2),
                normal = new[] { Round(normal[0]), Round(normal[1]), Round(normal[2]) },
                center_mm = new[]
                {
                    Round((box[0] + box[3]) * MToMm / 2.0),
                    Round((box[1] + box[4]) * MToMm / 2.0),
                    Round((box[2] + box[5]) * MToMm / 2.0)
                },
                box_min_mm = new[]
                {
                    Round(box[0] * MToMm),
                    Round(box[1] * MToMm),
                    Round(box[2] * MToMm)
                },
                box_max_mm = new[]
                {
                    Round(box[3] * MToMm),
                    Round(box[4] * MToMm),
                    Round(box[5] * MToMm)
                },
                center_source = "bounding_box"
            };
        }
    }
}
