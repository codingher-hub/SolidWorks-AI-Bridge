using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        public object InsertBom(InsertBomRequest request)
        {
            if (request == null)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请提供明细表的位置参数。", "request is missing.", 400);
            }

            if (!ValidBomDistance(request.x_mm) || !ValidBomDistance(request.y_mm) || request.table_anchor < 0 || request.table_anchor > 3)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "明细表的 x_mm、y_mm 和 table_anchor 无效。", "Invalid mm origin or table anchor.", 400);
            }

            var doc = RequireActiveDocument();
            var drawing = RequireDrawing(doc);
            ActivateDrawingSheet(drawing, request.sheet_name);
            var view = string.IsNullOrWhiteSpace(request.view_name) ? null : GetCurrentDrawingView(drawing, request.view_name.Trim());
            if (view == null)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请先扫描图纸视图并提供 view_name。", "view_name is required to attach an inserted BOM.", 400);
            }

            var detailLevel = (request.detail_level ?? "parts_only").Trim().ToLowerInvariant();
            var bomType = detailLevel == "parts_only" ? (int)swBomType_e.swBomType_PartsOnly
                : detailLevel == "top_level" ? (int)swBomType_e.swBomType_TopLevelOnly
                : detailLevel == "indented" ? (int)swBomType_e.swBomType_Indented
                : throw new ApiException(ErrorCodes.InvalidArgument, "detail_level 只支持 parts_only、top_level、indented。", "detail_level=" + detailLevel, 400);
            var template = string.IsNullOrWhiteSpace(request.bom_template) ? string.Empty : RequireExistingExportParent(request.bom_template.Trim());
            var configuration = view.ReferencedConfiguration ?? string.Empty;
            var before = CountDrawingBoms(drawing);
            var created = view.InsertBomTable3(request.table_anchor > 0, request.x_mm * MmToM, request.y_mm * MmToM, request.table_anchor, bomType, configuration, template, !request.include_hidden_components);
            doc.EditRebuild3();
            var after = CountDrawingBoms(drawing);
            var bom = after > before ? FindNewBom(drawing, before) : null;
            if (bom == null)
            {
                throw DrawingFailure("工程图没有新建明细表，请确认引用的装配体有已保存的零部件和可用的 BOM 模板。", "InsertBomTable3 returned null or produced no BOM.");
            }

            var rows = ReadBomTable(bom);
            var table = GetTable(bom);
            var dataRowCount = table.RowCount;
            if (dataRowCount < 2)
            {
                throw DrawingFailure("BOM 已插入但没有明细行，请确认装配体有未抑制的外部零部件。", "BOM table contains no detail rows: RowCount=" + dataRowCount);
            }

            FinishDrawingEdit(doc);
            rows["keeper"] = "solidworks_bom";
            rows["keep_linked"] = request.keep_linked;
            rows["view_name"] = view.GetName2();
            rows["configuration"] = configuration;
            rows["bom_type"] = detailLevel;
            rows["x_mm"] = Round(request.x_mm);
            rows["y_mm"] = Round(request.y_mm);
            rows["table_anchor"] = request.table_anchor;
            return rows;
        }

        private int CountDrawingBoms(IDrawingDoc drawing)
        {
            return FindBoms(drawing).Count();
        }

        private BomTableAnnotation FindNewBom(IDrawingDoc drawing, int startIndex)
        {
            return FindBoms(drawing).Skip(startIndex).FirstOrDefault();
        }

        private IEnumerable<BomTableAnnotation> FindBoms(IDrawingDoc drawing)
        {
            var sheet = drawing.GetCurrentSheet() as ISheet;
            return sheet == null ? Enumerable.Empty<BomTableAnnotation>() : GetAllBoms(sheet);
        }

        private static bool ValidBomDistance(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value >= -10000 && value <= 10000;
        }

        public object InsertDrawingBomBalloons(InsertBomBalloonsRequest request)
        {
            if (request == null)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请提供 BOM 球标设置。", "request is missing.", 400);
            }

            var doc = RequireActiveDocument();
            var drawing = RequireDrawing(doc);
            ActivateDrawingSheet(drawing, request.sheet_name);
            var view = string.IsNullOrWhiteSpace(request.view_name) ? null : GetCurrentDrawingView(drawing, request.view_name.Trim());
            if (view == null)
            {
                view = DrawingViews(drawing).FirstOrDefault(candidate => candidate.Type != (int)swDrawingViewTypes_e.swDrawingSheet);
            }

            if (view == null)
            {
                throw DrawingFailure("请先生成工程图视图和明细表，再创建球标。", "No view available for the balloons.");
            }

            var boms = CountDrawingBoms(drawing);
            if (boms == 0)
            {
                throw DrawingFailure("当前图纸没有 BOM，请先创建明细表。", "No BomTableAnnotation found on this sheet.");
            }

            if (request.start_number < 1 || request.start_number > 10000)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "start_number 必须在 1 到 10000 之间。", "start_number=" + request.start_number, 400);
            }

            var layout = NormalizeBalloonLayout(request.layout);
            var style = NormalizeBalloonShape(request.style);
            var upper = NormalizeBalloonText(request.upper_text);
            if (!drawing.ActivateView(view.GetName2()))
            {
                throw new ApiException(ErrorCodes.SelectionFailed, "无法激活工程图视图来标记球标。", "ActivateView failed.", 400);
            }

            doc.ClearSelection2(true);
            var before = ReadDrawingBalloons(doc).Count;
            var options = drawing.CreateAutoBalloonOptions();
            if (options == null)
            {
                throw DrawingFailure("无法读取 SolidWorks 球标选项。", "CreateAutoBalloonOptions returned null.");
            }

            options.Layout = layout;
            options.Style = style;
            options.Size = (int)swBalloonFit_e.swBF_5Chars;
            options.UpperTextContent = upper;
            options.ItemNumberStart = request.start_number;
            options.ItemNumberIncrement = 1;
            options.IgnoreMultiple = request.ignore_same_item;
            options.InsertMagneticLine = request.magnetic_line;
            options.ReverseDirection = false;
            options.EditBalloons = true;
            options.EditBalloonOption = (int)swBalloonItemNumbersOrder_e.swBalloonItemNumbers_FollowAssemblyOrder;
            doc.Extension.SelectByID2(view.GetName2(), "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0);
            var selectionManager = doc.SelectionManager as ISelectionMgr;
            var selected = selectionManager == null ? 0 : selectionManager.GetSelectedObjectCount2(-1);
            var selectedView = selected == 0 ? null : selectionManager.GetSelectedObject6(1, -1) as IView;
            if (selectedView == null || !string.Equals(selectedView.GetName2(), view.GetName2(), StringComparison.Ordinal))
            {
                throw new ApiException(ErrorCodes.SelectionFailed, "无法选中目标视图来放置 BOM 球标，请传入最近的 inspect_drawing 返回的 view_name。", "Selected drawing view was not selected.", 400);
            }

            var balloons = drawing.AutoBalloon5(options);
            doc.EditRebuild3();
            var after = ReadDrawingBalloons(doc);
            if (after.Count <= before)
            {
                throw DrawingFailure("没有创建任何 BOM 球标，请检查当前视图是否显示 BOM 中的零部件。", "AutoBalloon5 did not add a BOM balloon.");
            }

            FinishDrawingEdit(doc);
            return new Dictionary<string, object>
            {
                { "view_name", view.GetName2() },
                { "returned_balloons", (balloons as object[])?.Length ?? 0 },
                { "added_balloons", after.Count - before },
                { "balloon_count", after.Count },
                { "balloons", after },
                { "layout", layout },
                { "style", style },
                { "upper_text_content", upper }
            };
        }

        private static int NormalizeBalloonLayout(string layout)
        {
            switch ((layout ?? "square").Trim().ToLowerInvariant())
            {
                case "square":
                    return (int)swBalloonLayoutType_e.swDetailingBalloonLayout_Square;
                case "circle":
                    return (int)swBalloonLayoutType_e.swDetailingBalloonLayout_Circle;
                case "top":
                    return (int)swBalloonLayoutType_e.swDetailingBalloonLayout_Top;
                case "bottom":
                    return (int)swBalloonLayoutType_e.swDetailingBalloonLayout_Bottom;
                case "left":
                    return (int)swBalloonLayoutType_e.swDetailingBalloonLayout_Left;
                case "right":
                    return (int)swBalloonLayoutType_e.swDetailingBalloonLayout_Right;
                default:
                    throw new ApiException(ErrorCodes.InvalidArgument, "layout 只支持 square、circle、top、bottom、left、right。", "layout=" + layout, 400);
            }
        }

        private static int NormalizeBalloonShape(string shape)
        {
            switch ((shape ?? "circular").Trim().ToLowerInvariant())
            {
                case "circular":
                    return (int)swBalloonStyle_e.swBS_Circular;
                case "square":
                    return (int)swBalloonStyle_e.swBS_Square;
                case "triangle":
                    return (int)swBalloonStyle_e.swBS_Triangle;
                case "hexagon":
                    return (int)swBalloonStyle_e.swBS_Hexagon;
                default:
                    throw new ApiException(ErrorCodes.InvalidArgument, "style 只支持 circular、square、triangle、hexagon。", "style=" + shape, 400);
            }
        }

        private static int NormalizeBalloonText(string upper)
        {
            switch ((upper ?? "item_number").Trim().ToLowerInvariant())
            {
                case "item_number":
                    return (int)swBalloonTextContent_e.swBalloonTextItemNumber;
                case "quantity":
                    return (int)swBalloonTextContent_e.swBalloonTextQuantity;
                case "part_number":
                    return (int)swBalloonTextContent_e.swBalloonTextPartNumberBOM;
                case "custom":
                    return (int)swBalloonTextContent_e.swBalloonTextCustom;
                default:
                    throw new ApiException(ErrorCodes.InvalidArgument, "upper_text 只支持 item_number、quantity、part_number、custom。", "upper_text=" + upper, 400);
            }
        }
    }
}
