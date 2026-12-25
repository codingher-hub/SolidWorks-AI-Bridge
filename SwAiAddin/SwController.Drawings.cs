using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {

        public object CreateDrawingViews(CreateDrawingViewsRequest request)
        {
            ValidateDrawingViewRequest(request);
            var model = ResolveDrawingModel(request.model_path);
            var drawing = _swApp.ActiveDoc as IDrawingDoc;
            if (drawing == null)
            {
                CreateNewDocument("drawing", string.Empty, out _);
                drawing = _swApp.ActiveDoc as IDrawingDoc;
            }
            if (drawing == null)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "请切换到工程图或先新建工程图。", "Active document is not a drawing.", 400);
            }

            var view = CreateViewWithContext(model, request, (request.view_orientation ?? "front").Trim().ToLowerInvariant(), out var errors);
            if (view == null)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "未能从模型生成符合所选方向的工程图视图，请检查模型、模板和视图方向。", "errors=" + errors, 500);
            }

            var currentDrawing = _swApp.ActiveDoc as IDrawingDoc;
            if (currentDrawing == null)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "当前没有可编辑的工程图。", "Drawing is not active after view creation.", 400);
            }
            var scaleView = FindDrawingView(currentDrawing, view.GetName2());
            if (scaleView != null)
            {
                scaleView.ScaleDecimal = request.scale_numerator / request.scale_denominator;
            }
            if (request.layout == "projective")
            {
                drawing = _swApp.ActiveDoc as IDrawingDoc;
                ((IModelDoc2)drawing).EditRebuild3();
                var existing = DrawingViews(drawing).Count();
                var native = request.projection == "first_angle" ? drawing.Create1stAngleViews2(model.GetPathName()) : drawing.Create3rdAngleViews2(model.GetPathName());
                drawing = _swApp.ActiveDoc as IDrawingDoc;
                ((IModelDoc2)drawing).EditRebuild3();
                if (DrawingViews(drawing).Count() <= existing)
                {
                    throw new ApiException(ErrorCodes.FeatureCreateFailed, "未生成任何投影视图。", "projective layout added no views; result=" + native, 500);
                }
            }
            if (request.layout == "three_views")
            {
                drawing = _swApp.ActiveDoc as IDrawingDoc;
                if (drawing == null || drawing.GetViewCount() == 0)
                {
                    throw new ApiException(ErrorCodes.FeatureCreateFailed, "未能生成主视图，请检查工程图模板。", "No base view exists.", 500);
                }
                var beforeProjection = new HashSet<string>(DrawingViews(drawing).Select(ViewIdentity));
                var projected = request.projection == "first_angle" ? drawing.Create1stAngleViews2(model.GetPathName()) : drawing.Create3rdAngleViews2(model.GetPathName());
                drawing = _swApp.ActiveDoc as IDrawingDoc;
                ((IModelDoc2)drawing).EditRebuild3();
                var addedProjection = projected || DrawingViews(drawing).Any(item => !beforeProjection.Contains(ViewIdentity(item)));
                foreach (var candidate in DrawingViews(drawing).Where(item => !beforeProjection.Contains(ViewIdentity(item))))
                {
                    candidate.ScaleDecimal = request.scale_numerator / request.scale_denominator;
                }
                if (!addedProjection || !DrawingViews(drawing).Any(item => item.Type == (int)swDrawingViewTypes_e.swDrawingProjectedView))
                {
                    throw new ApiException(ErrorCodes.FeatureCreateFailed, "主视图已创建，但没有生成投影视图，请检查模板和投影方式。", "Projection layout added no view.", 500);
                }
            }
            drawing = _swApp.ActiveDoc as IDrawingDoc;
            ((IModelDoc2)drawing).EditRebuild3();
            var drawingSnapshot = InspectDrawing((IModelDoc2)drawing);
            if ((int)drawingSnapshot["view_count"] < 1)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "视图没有生成，请检查 SolidWorks 工程图模板。", "No view remains after rebuild.", 500);
            }

            InvalidateFaceCache();
            InvalidateAssemblyFaceCache();
            return drawingSnapshot;
        }

        private IModelDoc2 ResolveDrawingModel(string modelPath)
        {
            IModelDoc2 doc = null;
            if (!string.IsNullOrWhiteSpace(modelPath))
            {
                var fullPath = RequireExistingExportParent(modelPath.Trim());
                doc = FindExactOpenDocument(fullPath);
                if (doc == null && File.Exists(fullPath))
                {
                    var openErrors = 0;
                    var openWarnings = 0;
                    _swApp.OpenDoc6(fullPath, DocumentTypeFromPath(fullPath), (int)swOpenDocOptions_e.swOpenDocOptions_Silent, string.Empty, ref openErrors, ref openWarnings);
                    doc = FindExactOpenDocument(fullPath);
                }
            }
            else
            {
                foreach (var item in _swApp.GetDocuments() as object[] ?? Array.Empty<object>())
                {
                    var candidate = item as IModelDoc2;
                    if (candidate != null && candidate.GetType() == (int)swDocumentTypes_e.swDocPART)
                    {
                        doc = candidate;
                        if (!string.IsNullOrWhiteSpace(candidate.GetPathName()))
                        {
                            break;
                        }
                    }
                }
            }
            if (doc == null || doc.GetType() == (int)swDocumentTypes_e.swDocDRAWING)
            {
                throw new ApiException(ErrorCodes.DocumentNotFound, "找不到用于出图的零件模型，请传入已保存的零件 model_path。", "model_path=" + modelPath, 400);
            }
            return doc;
        }
        private IModelDoc2 FindExactOpenDocument(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            var fullPath = Path.GetFullPath(path);
            var byPath = _swApp.GetOpenDocumentByName(fullPath) as IModelDoc2;
            if (byPath != null && string.Equals(byPath.GetPathName(), fullPath, StringComparison.OrdinalIgnoreCase))
            {
                return byPath;
            }

            foreach (var item in _swApp.GetDocuments() as object[] ?? Array.Empty<object>())
            {
                var candidate = item as IModelDoc2;
                if (candidate != null && string.Equals(candidate.GetPathName(), fullPath, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static string ViewIdentity(IView view)
        {
            return (view.GetName2() ?? string.Empty) + "|" + view.Type;
        }

        private IView CreateDrawView(IDrawingDoc drawing, string modelPath, string viewName, double xMeters, double yMeters)
        {
            var active = _swApp.ActiveDoc as IDrawingDoc;
            if (active == null)
            {
                return null;
            }

            var sheet = active.GetCurrentSheet() as ISheet;
            if (sheet == null || !active.ActivateSheet(sheet.GetName()))
            {
                return null;
            }

            ((IModelDoc2)active).ClearSelection2(true);
            var view = active.CreateDrawViewFromModelView3(modelPath, viewName, xMeters, yMeters, 0.0);
            if (view == null)
            {
                return null;
            }

            return view;
        }

        private static string[] ViewNames(IModelDoc2 model)
        {
            return (model.GetModelViewNames() as object[] ?? Array.Empty<object>()).OfType<string>().Where(name => !string.IsNullOrWhiteSpace(name) && name.StartsWith("*")).ToArray();
        }

        private static string NativeViewName(IModelDoc2 model, string orientation)
        {
            var names = ViewNames(model);
            if (names.Length == 0)
            {
                return null;
            }
            if (string.Equals(orientation, "front", StringComparison.OrdinalIgnoreCase))
            {
                return names[0];
            }
            if (string.Equals(orientation, "isometric", StringComparison.OrdinalIgnoreCase))
            {
                return names.LastOrDefault(name => name.IndexOf("iso", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("等轴", StringComparison.Ordinal) >= 0) ?? names[0];
            }
            return names.FirstOrDefault(name => NormalizeOrientation(name) == orientation) ?? names[0];
        }
        private IView CreateViewWithContext(IModelDoc2 model, CreateDrawingViewsRequest request, string orientation, out int errors)
        {
            errors = 1;
            var modelPath = model.GetPathName();
            for (var attempt = 0; attempt < ViewNames(model).Length; attempt++)
            {
                var drawing = _swApp.ActiveDoc as IDrawingDoc;
                if (drawing == null || ((IModelDoc2)drawing).GetType() != (int)swDocumentTypes_e.swDocDRAWING)
                {
                    errors = 2;
                    return null;
                }

                var view = CreateDrawView(drawing, modelPath, NativeViewName(model, orientation), request.view_x_mm * MmToM, request.view_y_mm * MmToM);
                if (view == null)
                {
                    errors = 3;
                    return null;
                }

                var actualDrawing = _swApp.ActiveDoc as IDrawingDoc;
                if (actualDrawing == null || ((IModelDoc2)actualDrawing).GetType() != (int)swDocumentTypes_e.swDocDRAWING)
                {
                    errors = 4;
                    return null;
                }

                ((IModelDoc2)actualDrawing).EditRebuild3();
                var refDocument = view.ReferencedDocument as IModelDoc2;
                if (string.IsNullOrWhiteSpace(view.GetReferencedModelName()) || refDocument == null || refDocument.GetType() == (int)swDocumentTypes_e.swDocDRAWING)
                {
                    errors = 5;
                    return null;
                }

                if (string.Equals(NormalizeOrientation(view.GetOrientationName()), orientation, StringComparison.OrdinalIgnoreCase) || orientation == "front")
                {
                    errors = 0;
                    return view;
                }

                if (orientation == "isometric")
                {
                    errors = 0;
                    return view;
                }
                var matched = FindDrawingView(actualDrawing, view.GetName2());
                errors = 6;
                if (matched == null || !DeleteTemporaryView(actualDrawing, matched))
                {
                    errors = 7;
                    return null;
                }
            }
            return null;
        }
        private bool DeleteTemporaryView(IDrawingDoc drawing, IView view)
        {
            var doc = (IModelDoc2)drawing;
            var viewName = view.GetName2();
            if (string.IsNullOrWhiteSpace(viewName))
            {
                return false;
            }

            doc.ClearSelection2(true);
            var selectedByName = doc.Extension.SelectByID2(viewName, "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0);
            var manager = doc.SelectionManager as ISelectionMgr;
            var count = manager == null ? 0 : manager.GetSelectedObjectCount2(-1);
            var selectedType = manager == null ? 0 : manager.GetSelectedObjectType3(1, -1);
            var selected = manager == null ? null : manager.GetSelectedObject6(1, -1) as IView;
            if (selectedByName && count == 1 && selectedType == (int)swSelectType_e.swSelDRAWINGVIEWS && selected != null &&
                string.Equals(selected.GetName2(), viewName, StringComparison.OrdinalIgnoreCase) && selected.Type == view.Type)
            {
                doc.EditDelete();
                doc.EditRebuild3();
                return FindDrawingView(drawing, viewName) == null;
            }

            doc.ClearSelection2(true);
            return false;
        }

        private List<Dictionary<string, object>> CreateAdditionalDrawViews(IDrawingDoc drawing, IModelDoc2 model, CreateDrawingViewsRequest request, IView main, ref int errors)
        {
            var created = new List<Dictionary<string, object>>();
            var active = _swApp.ActiveDoc as IDrawingDoc;
            if (active == null || ((IModelDoc2)active).GetType() != (int)swDocumentTypes_e.swDocDRAWING)
            {
                return created;
            }
            if (request.layout != "projective")
            {
                return created;
            }
            var original = new HashSet<string>(DrawingViews(active).Select(ViewIdentity));
            var nativeProjection = request.projection == "first_angle" ? active.Create1stAngleViews2(model.GetPathName()) : active.Create3rdAngleViews2(model.GetPathName());
            var target = _swApp.ActiveDoc as IDrawingDoc;
            if (target == null)
            {
                return created;
            }
            ((IModelDoc2)target).EditRebuild3();
            foreach (var candidate in DrawingViews(target))
            {
                if (!original.Contains(ViewIdentity(candidate)))
                {
                    candidate.ScaleDecimal = request.scale_numerator / request.scale_denominator;
                    created.Add(DescribeDrawingView(candidate, target));
                }
            }
            if (!nativeProjection && created.Count == 0)
            {
                errors = 1;
            }
            return created;
        }

        private static string NormalizeOrientation(string value)
        {
            var result = (value ?? string.Empty).Trim().TrimStart('*');
            if (string.Equals(result, "前视", StringComparison.OrdinalIgnoreCase))
            {
                return "front";
            }
            return result.ToLowerInvariant();
        }
        private static IEnumerable<IView> ViewsIn(object value)
        {
            if (value is IView)
            {
                yield return (IView)value;
            }
            if (value is object[])
            {
                foreach (var item in (object[])value)
                {
                    foreach (var view in ViewsIn(item))
                    {
                        yield return view;
                    }
                }
            }
        }

        private static IEnumerable<IView> DrawingViews(IDrawingDoc drawing)
        {
            return ViewsIn(drawing.GetViews()).Reverse();
        }
        private IView FindDrawingView(IDrawingDoc drawing, string viewName)
        {
            return DrawingViews(drawing).FirstOrDefault(item => string.Equals(item.GetName2(), viewName, StringComparison.OrdinalIgnoreCase));
        }

        private IView GetCurrentDrawingView(IDrawingDoc drawing, string viewName)
        {
            if (string.IsNullOrWhiteSpace(viewName))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "view_name 不能为空。", "view_name is blank.", 400);
            }

            var view = FindDrawingView(drawing, viewName.Trim());
            if (view == null)
            {
                throw new ApiException("DRAWING_VIEW_NOT_FOUND", "当前图纸找不到指定视图。", "view_name=" + viewName, 400);
            }

            return view;
        }

        private static void ValidateDrawingViewRequest(CreateDrawingViewsRequest request)
        {
            if (request == null)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请提供工程图视图参数。", "request is null.", 400);
            }

            var projection = (request.projection ?? "first_angle").Trim().ToLowerInvariant();
            var layout = (request.layout ?? "three_views").Trim().ToLowerInvariant();
            var orientation = (request.view_orientation ?? "front").Trim().ToLowerInvariant();
            var orientations = new[] { "front", "back", "left", "right", "top", "bottom", "isometric" };
            var layouts = new[] { "three_views", "isometric", "projective" };
            if (projection != "first_angle" && projection != "third_angle" || !layouts.Contains(layout) || !orientations.Contains(orientation))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "视图布局、投影方式或方向无效。", "projection=" + projection + "; layout=" + layout + "; view_orientation=" + orientation, 400);
            }

            if (double.IsNaN(request.scale_numerator) || double.IsInfinity(request.scale_numerator) || double.IsNaN(request.scale_denominator) || double.IsInfinity(request.scale_denominator) || request.scale_numerator <= 0 || request.scale_denominator <= 0 || request.scale_numerator > 10000 || request.scale_denominator > 10000)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "视图比例必须为正数。", "scale_numerator=" + request.scale_numerator + "; scale_denominator=" + request.scale_denominator, 400);
            }

            foreach (var coordinate in new[] { request.view_x_mm, request.view_y_mm })
            {
                if (double.IsNaN(coordinate) || double.IsInfinity(coordinate) || Math.Abs(coordinate) > 10000)
                {
                    throw new ApiException(ErrorCodes.InvalidArgument, "视图坐标超出允许范围。", "view_x_mm and view_y_mm must be finite and within +/-10000 mm.", 400);
                }
            }
        }
        private Dictionary<string, object> InspectDrawing(IModelDoc2 active)
        {
            if (active.GetType() != (int)swDocumentTypes_e.swDocDRAWING)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "当前文档不是工程图，请切换到图纸。", "document_type=" + DocumentTypeName(active.GetType()), 400);
            }

            var drawing = (IDrawingDoc)active;
            var sheet = drawing.GetCurrentSheet() as ISheet;
            return InspectDrawingDocument(active, sheet);
        }

        public object InspectDrawing(InspectDrawingRequest request)
        {
            var doc = RequireActiveDocument();
            if (doc.GetType() != (int)swDocumentTypes_e.swDocDRAWING)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "当前不是工程图，请切换到工程图。", "inspecting a drawing requires a drawing document.", 400);
            }

            var drawing = (IDrawingDoc)doc;
            if (!string.IsNullOrWhiteSpace(request?.view_name))
            {
                var view = GetCurrentDrawingView(drawing, request.view_name);
                return DescribeDrawingView(view, drawing);
            }

            return InspectDrawing(doc);
        }

        private Dictionary<string, object> InspectDrawingDocument(IModelDoc2 document, ISheet sheet)
        {
            var drawing = (IDrawingDoc)document;
            var sheetData = new Dictionary<string, object>
            {
                { "name", sheet == null ? null : sheet.GetName() },
                { "template_name", sheet == null ? null : sheet.GetTemplateName() },
                { "properties", ReadDrawingSheetProperties(sheet) }
            };
            var size = new double[2];
            if (sheet != null)
            {
                sheet.GetSize(ref size[0], ref size[1]);
            }

            sheetData["size_mm"] = new[] { Round(size[0] * MToMm), Round(size[1] * MToMm) };
            var views = new List<Dictionary<string, object>>();
            foreach (var view in DrawingViews(drawing))
            {
                if (view.Type == (int)swDrawingViewTypes_e.swDrawingSheet)
                {
                    continue;
                }

                views.Add(DescribeDrawingView(view, drawing));
            }

            return new Dictionary<string, object>
            {

                { "template", document.GetPathName() },

                { "document_title", document.GetTitle() },
                { "sheet", sheetData },
                { "view_count", views.Count },
                { "views", views },
                { "boms", InspectDrawingBoms(drawing, views, sheet) }
            };
        }

        private static Dictionary<string, object> ReadDrawingSheetProperties(ISheet sheet)
        {
            if (sheet == null)
            {
                return new Dictionary<string, object>();
            }

            var readings = sheet.GetProperties();
            if (readings == null)
            {
                return new Dictionary<string, object>();
            }

            var values = readings as double[] ?? readings as Array as double[];
            if (values == null || values.Length < 4)
            {
                return new Dictionary<string, object>();
            }

            return new Dictionary<string, object>
            {
                { "scale_numerator", values[2] },
                { "scale_denominator", values[3] }
            };
        }

        private Dictionary<string, object> DescribeDrawingView(IView view, IDrawingDoc drawing)
        {
            var transform = view.GetViewXform() as double[];
            var dimensions = view.GetDisplayDimensionCount();
            var notes = view.GetNoteCount();
            var properties = new Dictionary<string, object>
            {
                { "name", view.GetName2() },
                { "orientation", view.GetOrientationName() },
                { "type", view.Type },
                { "scale_ratio", view.ScaleRatio },
                { "scale_decimal", Round(view.ScaleDecimal) },
                { "location_mm", transform != null && transform.Length >= 13 ? new[] { Round(transform[9] * MToMm), Round(transform[10] * MToMm) } : null },
                { "dimension_count", dimensions },
                { "note_count", notes },
                { "referenced_model", view.GetReferencedModelName() }
            };
            var section = view.GetSection() as IDrSection;
            if (section != null)
            {
                properties["section_label"] = section.GetLabel();
            }

            return properties;
        }

        private List<Dictionary<string, object>> InspectDrawingBoms(IDrawingDoc drawing, List<Dictionary<string, object>> views, ISheet sheet)
        {
            var items = new List<Dictionary<string, object>>();
            var placed = new List<Dictionary<string, object>>();
            if (sheet != null)
            {
                foreach (var item in GetAllBoms(sheet))
                {
                    placed.Add(ReadBomTable(item));
                }
            }

            return placed;
        }

        private static ITableAnnotation GetTable(BomTableAnnotation bom)
        {
            return (ITableAnnotation)((ITableAnnotation)bom);
        }

        private IEnumerable<BomTableAnnotation> GetAllBoms(ISheet sheet)
        {
            var boms = new List<BomTableAnnotation>();
            foreach (IView view in (sheet.GetViews() as object[] ?? Array.Empty<object>()).OfType<IView>())
            {
                foreach (var entry in view.GetTableAnnotations() as object[] ?? Array.Empty<object>())
                {
                    var candidate = entry as BomTableAnnotation;
                    if (candidate != null && !boms.Any(existing => ReferenceEquals(existing, candidate)))
                    {
                        boms.Add(candidate);
                    }
                }
            }

            return boms;
        }

        private Dictionary<string, object> DescribeBom(BomTableAnnotation bom)
        {
            var table = GetTable(bom);
            return new Dictionary<string, object>
            {
                { "row_count", table.RowCount },
                { "column_count", table.ColumnCount },
                { "annotation_name", bom.BomFeature == null ? string.Empty : bom.BomFeature.Name }
            };
        }

        private Dictionary<string, object> ReadBomTable(BomTableAnnotation bom)
        {
            var rows = new List<Dictionary<string, object>>();
            var table = GetTable(bom);
            var headerCount = table.GetHeaderCount();
            var columnCount = table.ColumnCount;
            for (var row = 0; row < table.RowCount; row++)
            {
                var cells = new List<string>();
                for (var column = 0; column < columnCount; column++)
                {
                    cells.Add(table.get_Text(row, column) ?? string.Empty);
                }

                var item = new Dictionary<string, object>
                {
                    { "row", row },
                    { "cells", cells },
                    { "is_header", row < headerCount }
                };
                if (row >= headerCount)
                {
                    var pathData = bom.GetModelPathNames(row, out var itemNumber, out var partNumber) as object[];
                    item["model_path"] = pathData != null && pathData.Length > 0 ? pathData[0] : null;
                    item["item_number"] = itemNumber;
                    item["part_number"] = partNumber;
                    item["components"] = (bom.GetComponents(row) as object[])?.Length ?? 0;
                }

                rows.Add(item);
            }

            return new Dictionary<string, object>
            {
                { "annotation_name", bom.BomFeature == null ? string.Empty : bom.BomFeature.Name },
                { "header_count", headerCount },
                { "row_count", table.RowCount },
                { "column_count", table.ColumnCount },
                { "rows", rows }
            };
        }

        private void FinishDrawingEdit(IModelDoc2 doc)
        {
            doc.EditRebuild3();
            doc.ClearSelection2(true);
            InvalidateFaceCache();
            InvalidateAssemblyFaceCache();
        }

        private static ApiException DrawingFailure(string message, string detail)
        {
            return new ApiException(ErrorCodes.FeatureCreateFailed, message, detail, 500);
        }
    }
}
