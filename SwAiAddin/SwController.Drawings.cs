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
        private const string DrawingResourceMissing = "DRAWING_RESOURCE_MISSING";
        private const string DrawingViewMissing = "DRAWING_VIEW_NOT_FOUND";
        private const string ExportFailed = "EXPORT_FAILED";

        public object CreateDrawingViews(CreateDrawingViewsRequest request)
        {
            ValidateDrawingViewRequest(request);
            var normalizedModelPath = string.IsNullOrWhiteSpace(request.model_path) ? null : RequireExistingExportParent(request.model_path.Trim());
            var targetDoc = RequireActiveDocument();
            var drawing = targetDoc as IDrawingDoc;
            if (drawing == null)
            {
                drawing = CreateNewDocument("drawing", string.Empty, out _) as IDrawingDoc;
            }

            if (drawing == null)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "请切换到工程图或先新建工程图。", "Active document is not a drawing.", 400);
            }

            var drawingModel = (IModelDoc2)drawing;
            var active = targetDoc != (IModelDoc2)drawing ? targetDoc : null;
            var drawingTitle = drawingModel.GetTitle();
            var drawingPath = drawingModel.GetPathName();
            var modelDoc = normalizedModelPath == null ? active : FindDocument(Path.GetFileName(normalizedModelPath), normalizedModelPath);
            if (modelDoc == null && normalizedModelPath == null)
            {
                modelDoc = DrawingViews(drawing).Select(view => view.ReferencedDocument).FirstOrDefault(document => document != null);
            }
            if (modelDoc == null && normalizedModelPath != null && File.Exists(normalizedModelPath))
            {
                var openErrors = 0;
                var openWarnings = 0;
                modelDoc = _swApp.OpenDoc6(normalizedModelPath, DocumentTypeFromPath(normalizedModelPath), (int)swOpenDocOptions_e.swOpenDocOptions_Silent, string.Empty, ref openErrors, ref openWarnings) as IModelDoc2;
            }

            if (modelDoc == null || modelDoc.GetType() == (int)swDocumentTypes_e.swDocDRAWING)
            {
                throw new ApiException(ErrorCodes.DocumentNotFound, "找不到用于出图的模型，请先打开模型或传入已保存的 model_path。", "model_path=" + normalizedModelPath, 400);
            }

            var modelNeedsActivation = _swApp.ActiveDoc != modelDoc;
            if (modelNeedsActivation)
            {
                ActivateAndDescribe(modelDoc);
            }

            ActivateAndDescribe(drawingModel);
            var activeDrawingDoc = _swApp.ActiveDoc as IModelDoc2;
            if (activeDrawingDoc == null || activeDrawingDoc.GetType() != (int)swDocumentTypes_e.swDocDRAWING || !string.Equals(activeDrawingDoc.GetTitle(), drawingTitle, StringComparison.OrdinalIgnoreCase))
            {
                var actualActive = _swApp.ActiveDoc as IModelDoc2;
                throw new ApiException(ErrorCodes.SelectionFailed, "无法把生成的工程图切到前台，未创建视图。", "Expected drawing=" + drawingTitle + " path=" + drawingPath + " active=" + (actualActive == null ? "null" : actualActive.GetTitle()), 500);
            }

            var modelTitle = Path.GetFileName(modelDoc.GetPathName());
            if (string.IsNullOrEmpty(modelTitle))
            {
                modelTitle = modelDoc.GetTitle();
            }

            try
            {
                var errors = 0;
                var view = CreateMainDrawingView(drawing, drawingModel, request, out errors);
                if (view == null)
                {
                    throw new ApiException(
                        ErrorCodes.FeatureCreateFailed,
                        "未能从指定模型生成工程图视图，请检查模型路径、工程图模板和所选方向。",
                        "CreateDrawViewFromModelView3 and layout fallbacks returned null. trace=" + string.Join(" ; ", _drawingViewTrace),
                        500);
                }

                if (request.scale_numerator > 0)
                {
                    view.ScaleDecimal = request.scale_numerator / request.scale_denominator;
                }

                if (request.layout == "isometric" || request.layout == "projected")
                {
                    errors = 0;
                    var extras = CreateAdditionalDrawViews(drawing, request, view, ref errors);
                    if (extras.Count == 0)
                    {
                        throw new ApiException(ErrorCodes.FeatureCreateFailed, "附加视图没有生成。", "layout=" + request.layout + " errors=" + errors, 500);
                    }
                }

                drawingModel.EditRebuild3();
                drawingModel.ClearSelection2(true);
                var result = InspectDrawing(drawingModel);
                if ((int)result["view_count"] < 1)
                {
                    throw new ApiException(ErrorCodes.FeatureCreateFailed, "视图没有真正生成，请检查 SolidWorks 工程图模板。", "No view remains after rebuild.", 500);
                }

                InvalidateFaceCache();
                InvalidateAssemblyFaceCache();
                return result;
            }
            finally
            {
                if (modelNeedsActivation)
                {
                    ActivateAndDescribe(drawingModel);
                }
            }
        }

        private View CreateMainDrawingView(IDrawingDoc drawing, IModelDoc2 model, CreateDrawingViewsRequest request, out int errors)
        {
            errors = 0;
            var modelName = model.GetPathName();
            if (string.IsNullOrWhiteSpace(modelName))
            {
                errors = 1;
                return null;
            }

            var orientation = (request.view_orientation ?? "front").Trim().ToLowerInvariant();
            var viewNames = model.GetModelViewNames() as object[];
            var available = viewNames == null ? Array.Empty<string>() : viewNames.OfType<string>().ToArray();
            var viewName = available.FirstOrDefault(candidate => string.Equals(candidate.TrimStart('*'), orientation, StringComparison.OrdinalIgnoreCase))
                ?? "*" + char.ToUpperInvariant(orientation[0]) + orientation.Substring(1);
            _drawingViewTrace.Add("model=" + modelName + "; direction=" + viewName + "; names=" + string.Join("|", available));
            var before = new HashSet<string>(DrawingViews(drawing).Select(item => item.GetName2() ?? string.Empty), StringComparer.OrdinalIgnoreCase);
            drawing.ActivateSheet(((ISheet)drawing.GetCurrentSheet()).GetName());
            ((IModelDoc2)drawing).ClearSelection2(true);
            var created = drawing.CreateDrawViewFromModelView3(modelName, viewName, request.view_x_mm * MmToM, request.view_y_mm * MmToM, 0.0);
            if (created != null)
            {
                return created;
            }

            ((IModelDoc2)drawing).EditRebuild3();
            var newViews = DrawingViews(drawing).Where(item => !before.Contains(item.GetName2() ?? string.Empty)).ToList();
            _drawingViewTrace.Add("after create=" + string.Join("|", newViews.Select(item => (item.GetName2() ?? "") + ":" + item.Type)));
            var exact = newViews.FirstOrDefault(item => string.Equals((item.GetOrientationName() ?? string.Empty).TrimStart('*'), orientation, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
            {
                return (View)exact;
            }

            if (newViews.Count > 0)
            {
                var createdView = newViews[0] as View;
                return createdView;
            }

            if ((request.layout == "three_views" || request.layout == "projected") && newViews.Count == 0 && request.projection.Length > 0 && request.projection != "first_angle")
            {
                var layoutOk = drawing.Create3rdAngleViews2(modelName);
                ((IModelDoc2)drawing).EditRebuild3();
                if (layoutOk && DrawingViews(drawing).Any(item => !before.Contains(item.GetName2() ?? string.Empty)))
                {
                    return (View)newViews.FirstOrDefault() ?? DrawingViews(drawing).OfType<View>().FirstOrDefault(item => item.Type != (int)swDrawingViewTypes_e.swDrawingSheet);
                }
            }

            errors = string.IsNullOrWhiteSpace(modelName) ? 1 : 0;
            _drawingViewTrace.Add("after fallbacks=" + string.Join("|", DrawingViews(drawing).Select(item => (item.GetName2() ?? "") + ":" + item.Type)));
            return null;
        }

        private List<string> _drawingViewTrace = new List<string>();

        private static bool IsOrientation(IView view, string orientation)
        {
            var viewOrientation = (view.GetOrientationName() ?? string.Empty).TrimStart('*');
            return string.Equals(viewOrientation, orientation, StringComparison.OrdinalIgnoreCase) || string.Equals(viewOrientation, "*" + orientation, StringComparison.OrdinalIgnoreCase);
        }

        private IView FindOrientationView(IDrawingDoc drawing, string orientation)
        {
            return DrawingViews(drawing).FirstOrDefault(item =>
                string.Equals((item.GetOrientationName() ?? string.Empty).TrimStart('*'), orientation, StringComparison.OrdinalIgnoreCase));
        }

        private List<Dictionary<string, object>> CreateAdditionalDrawViews(IDrawingDoc drawing, CreateDrawingViewsRequest request, IView main, ref int errors)
        {
            var created = new List<Dictionary<string, object>>();
            if (request.layout == "isometric")
            {
                var iso = FindOrientationView(drawing, "isometric");
                if (iso == null && IsOrientation(main, "isometric"))
                {
                    iso = main;
                }

                if (iso == null)
                {
                    var referenced = main.ReferencedDocument;
                    var sourceModel = referenced == null ? main.GetReferencedModelName() : referenced.GetPathName();
                    iso = drawing.CreateDrawViewFromModelView3(sourceModel, "*Isometric", request.view_x_mm * MmToM, request.view_y_mm * MmToM, 0);
                }

                if (iso != null)
                {
                    created.Add(DescribeDrawingView(iso, drawing));
                }

                return created;
            }

            if (request.layout == "section" || request.layout == "detail")
            {
                errors = 1;
                return created;
            }

            var before = new HashSet<string>(DrawingViews(drawing).Select(item => item.GetName2() ?? string.Empty), StringComparer.OrdinalIgnoreCase);
            var referencedModel = main.ReferencedDocument;
            var source = referencedModel == null ? main.GetReferencedModelName() : referencedModel.GetPathName();
            var ok = request.projection == "first_angle"
                ? drawing.Create1stAngleViews2(source)
                : drawing.Create3rdAngleViews2(source);
            ((IModelDoc2)drawing).EditRebuild3();
            if (!ok)
            {
                errors = 1;
                return created;
            }

            foreach (var view in DrawingViews(drawing))
            {
                if (!before.Contains(view.GetName2() ?? string.Empty))
                {
                    created.Add(DescribeDrawingView(view, drawing));
                }
            }

            return created;
        }

        private IEnumerable<IView> DrawingViews(IDrawingDoc drawing)
        {
            var all = drawing.GetViews() as object[];
            if (all == null)
            {
                return Enumerable.Empty<IView>();
            }

            return all.OfType<IView>();
        }

        private IView FindDrawingView(IDrawingDoc drawing, string viewName)
        {
            return DrawingViews(drawing).FirstOrDefault(item =>
                string.Equals(item.GetName2(), viewName, StringComparison.OrdinalIgnoreCase));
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
                throw new ApiException(DrawingViewMissing, "当前图纸找不到指定视图。", "view_name=" + viewName, 400);
            }

            return view;
        }

        private static void ValidateDrawingViewRequest(CreateDrawingViewsRequest request)
        {
            if (request == null)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请提供工程图视图参数。", "request is null.", 400);
            }

            var projection = (request.projection ?? string.Empty).Trim().ToLowerInvariant();
            if (projection.Length > 0 && projection != "first_angle" && projection != "third_angle")
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "projection 只支持 first_angle 或 third_angle。", "projection=" + request.projection, 400);
            }

            var layout = (request.layout ?? "three_views").Trim().ToLowerInvariant();
            if (!new[] { "three_views", "isometric", "projected", "section", "detail" }.Contains(layout))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "layout 不支持。", "layout=" + request.layout, 400);
            }

            var orientation = (request.view_orientation ?? "front").Trim().ToLowerInvariant();
            if (!new[] { "front", "back", "top", "bottom", "left", "right", "isometric" }.Contains(orientation))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "view_orientation 不支持。", "view_orientation=" + request.view_orientation, 400);
            }

            if (double.IsNaN(request.scale_numerator) || double.IsInfinity(request.scale_numerator) ||
                double.IsNaN(request.scale_denominator) || double.IsInfinity(request.scale_denominator) ||
                request.scale_numerator < 0 || request.scale_denominator <= 0)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "比例必须非负，且分母大于 0。", "scale is invalid.", 400);
            }

            if (double.IsNaN(request.detail_center_x_mm) || double.IsNaN(request.detail_center_y_mm) ||
                double.IsInfinity(request.detail_center_x_mm) || double.IsInfinity(request.detail_center_y_mm) ||
                double.IsNaN(request.detail_magnification) || double.IsInfinity(request.detail_magnification) ||
                request.detail_magnification <= 0 || request.view_rotation_deg < -180 || request.view_rotation_deg > 180)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "详图中心或放大比例无效。", "detail options are invalid.", 400);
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
                { "document_title", document.GetTitle() },
                { "template", document.GetPathName() },
                { "active_title", _swApp.ActiveDoc == null ? null : ((IModelDoc2)_swApp.ActiveDoc).GetTitle() },
                { "view_trace", _drawingViewTrace.ToArray() },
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
            _drawingViewTrace.Add("generated name=" + view.GetName2() + "; orientation=" + view.GetOrientationName() + "; type=" + view.Type + "; model=" + view.GetReferencedModelName());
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
