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
        public object InspectAssembly()
        {
            var doc = RequireAssemblyDocument();
            var results = CollectComponentInfos((IAssemblyDoc)doc);
            return new Dictionary<string, object>
            {
                { "document_title", doc.GetTitle() },
                { "component_count", results.Count },
                { "components", results }
            };
        }

        private List<Dictionary<string, object>> CollectComponentInfos(IAssemblyDoc assembly)
        {
            var results = new List<Dictionary<string, object>>();
            var components = assembly.GetComponents(true) as object[];
            if (components == null)
            {
                return results;
            }

            foreach (var componentObject in components)
            {
                var component = componentObject as IComponent2;
                if (component != null)
                {
                    results.Add(BuildComponentInfo(component));
                }
            }

            return results;
        }

        private Dictionary<string, object> BuildComponentInfo(IComponent2 component)
        {
            var transform = component.Transform2 as IMathTransform;
            var componentPath = component.GetPathName() ?? string.Empty;
            var bodies = component.GetBodies2((int)swBodyType_e.swSolidBody) as object[];
            var children = component.GetChildren() as object[];
            return new Dictionary<string, object>
            {
                { "component_name", component.Name2 },
                { "path", componentPath },
                { "position_mm", TransformOriginMm(transform) },
                { "suppressed", component.GetSuppression2() ==
                    (int)swComponentSuppressionState_e.swComponentSuppressed },
                { "body_count", bodies == null ? 0 : bodies.Length },
                { "suppression", component.GetSuppression2() },
                { "is_subassembly", string.Equals(
                    Path.GetExtension(componentPath),
                    ".sldasm",
                    StringComparison.OrdinalIgnoreCase) },
                { "child_count", children == null ? 0 : children.Length }
            };
        }

        public object InspectAssemblyFaces()
        {
            var doc = RequireAssemblyDocument();
            InvalidateAssemblyFaceCache(false);
            _assemblyFaceCacheDocumentKey = DocumentKey(doc);
            var faces = new List<Dictionary<string, object>>();
            var components = ((IAssemblyDoc)doc).GetComponents(true) as object[];
            var faceId = 1;
            if (components != null)
            {
                foreach (var componentObject in components)
                {
                    var component = componentObject as IComponent2;
                    if (component != null && !component.IsSuppressed())
                    {
                        CollectComponentFaces(component, ref faceId, faces);
                    }
                }
            }

            return new Dictionary<string, object>
            {
                { "document_title", doc.GetTitle() },
                { "total_faces", faces.Count },
                { "faces", faces }
            };
        }

        private void CollectComponentFaces(
            IComponent2 component,
            ref int faceId,
            List<Dictionary<string, object>> faces)
        {
            var bodies = component.GetBodies2((int)swBodyType_e.swSolidBody) as object[];
            if (bodies == null)
            {
                return;
            }

            foreach (var bodyObject in bodies)
            {
                var body = bodyObject as IBody2;
                var bodyFaces = body == null ? null : body.GetFaces() as object[];
                if (bodyFaces == null)
                {
                    continue;
                }

                foreach (var faceObject in bodyFaces)
                {
                    var face = faceObject as IFace2;
                    if (face != null)
                    {
                        AddAssemblyFace(component, face, ref faceId, faces);
                    }
                }
            }
        }

        private void AddAssemblyFace(
            IComponent2 component,
            IFace2 face,
            ref int faceId,
            List<Dictionary<string, object>> faces)
        {
            var surface = face.GetSurface() as ISurface;
            if (surface == null)
            {
                return;
            }

            var transform = component.Transform2 as IMathTransform;
            var center = GetBoxCenterMm(face.GetBox() as double[]);
            _assemblyFaceCache.Add(faceId, new AssemblyFaceEntry
            {
                Component = component,
                Face = face,
                ComponentName = component.Name2
            });

            faces.Add(new Dictionary<string, object>
            {
                { "face_id", faceId },
                { "component_name", component.Name2 },
                { "is_planar", surface.IsPlane() },
                { "is_cylinder", surface.IsCylinder() },
                { "area_mm2", Round(face.GetArea() * M2ToMm2) },
                { "center_mm", ToAssemblyPointMm(center, transform) },
                { "normal", ToAssemblyVector(face.Normal as double[], transform) }
            });
            faceId++;
        }

        private static double[] GetBoxCenterMm(double[] box)
        {
            return box == null || box.Length < 6
                ? null
                : new[]
                {
                    (box[0] + box[3]) / 2.0,
                    (box[1] + box[4]) / 2.0,
                    (box[2] + box[5]) / 2.0
                };
        }
    }
}
