using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        public object InsertDrawingDimensions(InsertDrawingDimensionsRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.view_name))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "view_name 必须提供绘图扫描返回的视图名。", "view_name is missing.", 400);
            }

            if (request.option < 0 || request.option > 3)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "option 只能是 0、1、2、3。", "option=" + request.option, 400);
            }

            if (!request.insert_dimension_items && !request.insert_model_annotations)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请至少启用尺寸或模型注释之一。", "Nothing requested.", 400);
            }

            var source = RequireActiveDocument();
            var drawing = RequireDrawing(source);
            var doc = (IModelDoc2)drawing;
            var view = GetCurrentDrawingView(drawing, request.view_name.Trim());
            if (!drawing.ActivateView(view.GetName2()))
            {
                throw new ApiException(ErrorCodes.SelectionFailed, "无法激活该视图，请重新扫描视图。", "ActivateView returned false.", 400);
            }

            var before = CountDrawingDimensions(view);
            if (request.insert_dimension_items)
            {
                doc.ClearSelection2(true);
                drawing.InsertModelDimensions(request.option);
            }

            if (request.insert_model_annotations)
            {
                doc.ClearSelection2(true);
                drawing.InsertModelAnnotations3(0, (int)swInsertAnnotation_e.swInsertDimensions + (int)swInsertAnnotation_e.swInsertNotes, false, true, false, true);
            }

            doc.EditRebuild3();
            var after = CountDrawingDimensions(view);
            if (request.insert_dimension_items && after == 0)
            {
                throw DrawingFailure("模型中没有可插入到该视图的尺寸；可先加入草图尺寸或改用工程图备注。", "Display dimensions before=" + before + " after=" + after);
            }

            var notes = ReadDrawingNotes(view);
            var balloons = ReadDrawingBalloons(doc);
            FinishDrawingEdit(doc);
            var result = DescribeDrawingView(view, drawing);
            result["added_dimensions"] = after - before;
            result["view_notes"] = request.include_notes ? notes : new List<Dictionary<string, object>>();
            result["sheet_balloons"] = request.include_balloons ? balloons : new List<Dictionary<string, object>>();
            return result;
        }

        private static int CountDrawingDimensions(IView view)
        {
            return view.GetDisplayDimensionCount();
        }

        private static List<Dictionary<string, object>> ReadDrawingNotes(IView view)
        {
            var notes = new List<Dictionary<string, object>>();
            foreach (var item in view.GetNotes() as object[] ?? Array.Empty<object>())
            {
                var note = item as Note;
                if (note == null)
                {
                    continue;
                }

                notes.Add(new Dictionary<string, object>
                {
                    { "text", note.GetText() },
                    { "is_balloon", note.IsBomBalloon() }
                });
            }

            return notes;
        }

        private static List<Dictionary<string, object>> ReadDrawingBalloons(IModelDoc2 doc)
        {
            var annotations = doc.Extension.GetAnnotations() as object[];
            if (annotations == null)
            {
                return new List<Dictionary<string, object>>();
            }

            var balloons = new List<Dictionary<string, object>>();
            foreach (var item in annotations.OfType<INote>())
            {
                if (item.IsBomBalloon())
                {
                    balloons.Add(new Dictionary<string, object>
                    {
                        { "text", item.GetText() },
                        { "style", item.GetBalloonStyle() }
                    });
                }
            }

            return balloons;
        }

        public object InsertDrawingAnnotation(InsertDrawingAnnotationRequest request)
        {
            var source = RequireActiveDocument();
            var drawing = RequireDrawing(source);
            var doc = (IModelDoc2)drawing;
            if (request == null)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请提供备注内容。", "request is missing.", 400);
            }

            if (double.IsNaN(request.x_mm) || double.IsInfinity(request.x_mm) || double.IsNaN(request.y_mm) || double.IsInfinity(request.y_mm) || double.IsNaN(request.height_mm) || double.IsInfinity(request.height_mm) || request.height_mm <= 0 || request.height_mm > 50 || double.IsNaN(request.angle_deg) || double.IsInfinity(request.angle_deg) || Math.Abs(request.angle_deg) > 360)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "备注位置、字高或角度无效。", "note placement or text height is invalid.", 400);
            }

            var kind = (request.kind ?? "note").Trim().ToLowerInvariant();
            if (kind != "note" && kind != "balloon")
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "kind 只支持 note 或 balloon。", "kind=" + request.kind, 400);
            }

            var text = (request.text ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "text 不能为空。", "Missing annotation text.", 400);
            }

            if (text.Length > 2000)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "text 不超过 2000 个字符。", "Annotation text too long.", 400);
            }

            ActivateDrawingSheet(drawing, request.sheet_name);
            var view = string.IsNullOrWhiteSpace(request.view_name) ? null : GetCurrentDrawingView(drawing, request.view_name.Trim());
            if (view != null)
            {
                drawing.ActivateView(view.GetName2());
            }

            doc.ClearSelection2(true);
            Note created;
            var beforeBalloonCount = ReadDrawingBalloons(doc).Count;
            if (kind == "balloon")
            {
                var balloonStyle = (request.balloon_style ?? "circular").Trim().ToLowerInvariant();
                if (balloonStyle != "circular" && balloonStyle != "square" && balloonStyle != "triangle" && balloonStyle != "hexagon")
                {
                    throw new ApiException(ErrorCodes.InvalidArgument, "balloon_style 只支持 circular、square、triangle 或 hexagon。", "balloon_style=" + request.balloon_style, 400);
                }

                if (view == null)
                {
                    throw new ApiException(ErrorCodes.InvalidArgument, "选择标注样式后请提供对应的 view_name。", "Balloon requires a view name.", 400);
                }

                drawing.InsertNewNote2(text, string.Empty, true, false, 0, 0, request.angle_deg * DegToRad, MapBalloonStyle(balloonStyle), (short)swBalloonFit_e.swBF_5Chars, 0, 0);
                doc.EditRebuild3();
                created = DrawingNotes(drawing).LastOrDefault(note => note.IsBomBalloon() && string.Equals(note.GetText() ?? string.Empty, text, StringComparison.Ordinal));
            }
            else
            {
                created = drawing.CreateText2(text, request.x_mm * MmToM, request.y_mm * MmToM, 0.0, request.height_mm * MmToM, request.angle_deg * DegToRad) as Note;
            }

            doc.EditRebuild3();
            var notes = DrawingNotes(drawing).ToList();
            if (created == null)
            {
                created = notes.LastOrDefault(note => string.Equals(note.GetText()?.Replace("\r\n", "\n") ?? string.Empty, text, StringComparison.Ordinal));
                if (created == null)
                {
                    throw DrawingFailure("备注未创建，请检查当前图纸、字体及定位。", "No matching Note returned by the drawing.");
                }
            }

            if (kind == "balloon" && ReadDrawingBalloons(doc).Count <= beforeBalloonCount)
            {
                throw DrawingFailure("工程图球标没有增加，请检查当前视图和样式。", "BOM balloon count did not increase.");
            }

            if (notes.All(note => !ReferenceEquals(note, created)))
            {
                throw DrawingFailure("新备注未出现在工程图特征中。", "Created note is not in the drawing feature tree.");
            }

            FinishDrawingEdit(doc);
            return new Dictionary<string, object>
            {
                { "kind", kind },
                { "text", created.GetText() },
                { "balloon", created.IsBomBalloon() },
                { "view_name", view == null ? null : view.GetName2() },
                { "position_mm", new[] { Round(request.x_mm), Round(request.y_mm) } },
                { "height_mm", Round(request.height_mm) }
            };
        }

        private static IEnumerable<Note> DrawingNotes(IDrawingDoc drawing)
        {
            var notes = new List<Note>();
            var feature = ((IModelDoc2)drawing).FirstFeature() as IFeature;
            while (feature != null)
            {
                if (string.Equals(feature.GetTypeName2(), "Note", StringComparison.OrdinalIgnoreCase))
                {
                    var note = feature.GetSpecificFeature2() as Note;
                    if (note != null)
                    {
                        notes.Add(note);
                    }
                }

                feature = feature.GetNextFeature() as IFeature;
            }

            return notes;
        }

        private static short MapBalloonStyle(string style)
        {
            switch (style)
            {
                case "square":
                    return (short)swBalloonStyle_e.swBS_Square;
                case "triangle":
                    return (short)swBalloonStyle_e.swBS_Triangle;
                case "hexagon":
                    return (short)swBalloonStyle_e.swBS_Hexagon;
                default:
                    return (short)swBalloonStyle_e.swBS_Circular;
            }
        }

        private static IDrawingDoc RequireDrawing(IModelDoc2 doc)
        {
            var drawing = doc as IDrawingDoc;
            if (drawing == null)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "当前文档不是工程图，请切换到图纸。", "Document is not a drawing.", 400);
            }

            return drawing;
        }

        private static void ActivateDrawingSheet(IDrawingDoc drawing, string sheetName)
        {
            if (!string.IsNullOrWhiteSpace(sheetName) && !drawing.ActivateSheet(sheetName.Trim()))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "找不到指定图纸，请先扫描当前图纸名。", "sheet_name=" + sheetName, 400);
            }
        }
    }
}
