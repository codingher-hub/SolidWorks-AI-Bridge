using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        private string RequireExistingExportParent(string path)
        {
            var fullPath = string.IsNullOrWhiteSpace(path) ? string.Empty : path.Trim();
            if (fullPath.Length == 0 || !Path.IsPathRooted(fullPath))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请提供绝对文件路径。", "path is not absolute.", 400);
            }

            var parent = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "目标所在文件夹不存在，请先创建文件夹。", "export parent=" + parent, 400);
            }

            return fullPath;
        }

        private string PrepareExportPath(string path, string extension, bool overwrite, string sourcePath)
        {
            var fullPath = RequireExistingExportParent(path);
            if (!string.Equals(Path.GetExtension(fullPath), extension, StringComparison.OrdinalIgnoreCase))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "目标文件扩展名必须是 " + extension + "。", "output_path=" + fullPath, 400);
            }

            if (!string.IsNullOrWhiteSpace(sourcePath) && string.Equals(Path.GetFullPath(fullPath), Path.GetFullPath(sourcePath), StringComparison.OrdinalIgnoreCase))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "输出路径不能覆盖当前 SolidWorks 源文档。", "output_path is equal to the model or drawing path.", 400);
            }

            if (File.Exists(fullPath) && !overwrite)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "目标文件已存在，请设置 overwrite=true。", "output file exists.", 400);
            }

            if (fullPath.Length > 245)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "目标路径过长，请缩短目录或文件名。", "export path length=" + fullPath.Length, 400);
            }

            return fullPath;
        }

        public object ExportManufacturing(ExportManufacturingRequest request)
        {
            if (request == null)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请提供 target、format、output_path 和企业导出选项。", "request is missing.", 400);
            }

            var target = (request.target ?? string.Empty).Trim().ToLowerInvariant();
            var format = (request.format ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
            var needsDrawing = target == "drawing";
            var needsModel = target == "part" || target == "assembly";
            var supportedFormat = target == "part" && (format == "step" || format == "stp" || format == "stl")
                || target == "assembly" && (format == "step" || format == "stp")
                || needsDrawing && (format == "pdf" || format == "dxf");
            if (!supportedFormat)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "组合不支持：part 支持 step/stl；assembly 支持 step；drawing 支持 pdf/dxf。", "target=" + target + " format=" + format, 400);
            }

            var active = RequireActiveDocument();
            var sourceDoc = active;
            if (needsDrawing)
            {
                if (active.GetType() != (int)swDocumentTypes_e.swDocDRAWING)
                {
                    throw new ApiException(ErrorCodes.UnsupportedDocument, "导出 PDF 或 DXF 前请切换到工程图。", "Expected an active drawing.", 400);
                }
            }
            else if (active.GetType() != (target == "part" ? (int)swDocumentTypes_e.swDocPART : (int)swDocumentTypes_e.swDocASSEMBLY))
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, target == "part" ? "导出零件前请切换到零件。" : "导出装配体 STEP 前请切换到装配体。", "Target does not match active document.", 400);
            }

            var extension = "." + (format == "stp" ? "step" : format);
            var outputPath = PrepareExportPath(request.output_path, extension, request.overwrite, active.GetPathName());
            if (needsDrawing && format == "dxf")
            {
                return ExportDrawingDxf((IDrawingDoc)active, outputPath, request.overwrite);
            }

            if (!needsDrawing)
            {
                active.ClearSelection2(true);
                if (format == "stl" && !request.export_as_single_body && active.GetType() == (int)swDocumentTypes_e.swDocPART)
                {
                    return ExportPartStl((IPartDoc)active, outputPath, request.export_as_single_body, request.overwrite);
                }
            }

            var errors = 0;
            var warnings = 0;
            IExportPdfData pdfData = null;
            var oldPreference = 0;
            var oldQuality = 0;
            var preferenceChanged = false;
            var qualityChanged = false;
            bool ok;
            try
            {
                if (format == "pdf")
                {
                    pdfData = _swApp.GetExportFileData((int)swExportDataFileType_e.swExportPdfData) as IExportPdfData;
                    if (pdfData == null)
                    {
                        throw DrawingFailure("SolidWorks 没有提供 PDF 导出设置。", "GetExportFileData(swExportPdfData) returned null.");
                    }

                    var sheetCount = ((IDrawingDoc)active).GetSheetCount();
                    var selectedPdfSheets = pdfData.SetSheets((int)swExportDataSheetsToExport_e.swExportData_ExportAllSheets, null);
                    if (!selectedPdfSheets && pdfData.GetWhichSheets() != (int)swExportDataSheetsToExport_e.swExportData_ExportAllSheets)
                    {
                        throw DrawingFailure("无法设置 PDF 输出图纸范围。", "SetSheets(ExportAllSheets) returned false. sheet_count=" + sheetCount + " configured=" + pdfData.GetWhichSheets());
                    }

                    pdfData.ExportAs3D = false;
                    pdfData.ViewPdfAfterSaving = false;
                }

                if (format == "stl")
                {
                    oldPreference = _swApp.GetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swExportStlUnits);
                    preferenceChanged = _swApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swExportStlUnits, (int)swLengthUnit_e.swMM);
                    if (!preferenceChanged)
                    {
                        throw DrawingFailure("无法设置 STL 的毫米输出单位。", "Could not set swExportStlUnits to swMM.");
                    }
                    oldQuality = _swApp.GetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality);
                    qualityChanged = _swApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality, (int)swSTLQuality_e.swSTLQuality_Fine);
                    if (!qualityChanged)
                    {
                        throw DrawingFailure("无法设置 STL 精度。", "Could not set swSTLQuality to Fine.");
                    }
                }

                ok = active.Extension.SaveAs3(outputPath, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, pdfData, null, ref errors, ref warnings);
                if (!ok || errors != 0 || warnings != 0 || !File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
                {
                    throw DrawingFailure("SolidWorks 没有成功导出制造文件。", "SaveAs3 ok=" + ok + " errors=" + errors + " warnings=" + warnings + " exists=" + File.Exists(outputPath));
                }
            }
            catch (COMException ex)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 导出失败，请检查模型状态和导出路径。", ex.ToString(), 500);
            }
            finally
            {
                if (format == "stl" && preferenceChanged)
                {
                    _swApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swExportStlUnits, oldPreference);
                }

                if (format == "stl" && qualityChanged)
                {
                    _swApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality, oldQuality);
                }
            }

            var exportWarnings = warnings;

            return new Dictionary<string, object>
            {
                { "target", target },
                { "format", format == "stp" ? "step" : format },
                { "path", outputPath },
                { "bytes", new FileInfo(outputPath).Length },
                { "exported", true },
                { "warnings", exportWarnings }
            };
        }

        private object ExportPartStl(IPartDoc part, string outputPath, bool assemblyOption, bool overwrite)
        {
            var errors = 0;
            var warnings = 0;
            var previousUnits = _swApp.GetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swExportStlUnits);
            var previousQuality = _swApp.GetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality);
            try
            {
                if (!_swApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swExportStlUnits, (int)swLengthUnit_e.swMM) || !_swApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality, (int)swSTLQuality_e.swSTLQuality_Fine))
                {
                    throw DrawingFailure("无法设置 STL 的毫米单位或精度。", "Failed to configure STL export.");
                }

                var ok = ((IModelDoc2)part).Extension.SaveAs3(outputPath, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref errors, ref warnings);
                if (!ok || errors != 0 || warnings != 0 || !File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
                {
                    throw DrawingFailure("SolidWorks 没有成功导出 STL。", "SaveAs3 ok=" + ok + " errors=" + errors + " warnings=" + warnings + " exists=" + File.Exists(outputPath));
                }
            }
            catch (COMException ex)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 导出 STL 失败，请检查模型状态和导出路径。", ex.ToString(), 500);
            }
            finally
            {
                _swApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swExportStlUnits, previousUnits);
                _swApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality, previousQuality);
            }

            return new Dictionary<string, object>
            {
                { "target", "part" },
                { "format", "stl" },
                { "path", outputPath },
                { "bytes", new FileInfo(outputPath).Length },
                { "exported", true },
                { "export_as_single_body", assemblyOption },
                { "units", "mm" },
                { "warnings", warnings }
            };
        }

        public object ExportDrawingDxf(ExportDrawingDxfRequest request)
        {
            var doc = RequireActiveDocument();
            if (doc.GetType() != (int)swDocumentTypes_e.swDocDRAWING)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "导出 DXF 前请切换到工程图。", "Expected an active drawing.", 400);
            }

            var requestPath = request?.output_path;
            if (request == null)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "请提供 output_path 和 overwrite。", "request is missing.", 400);
            }

            var outputPath = PrepareExportPath(requestPath, ".dxf", request.overwrite, doc.GetPathName());
            return ExportDrawingDxf((IDrawingDoc)doc, outputPath, request.overwrite);
        }

        private object ExportDrawingDxf(IDrawingDoc drawing, string outputPath, bool overwrite)
        {
            var doc = (IModelDoc2)drawing;
            var errors = 0;
            var warnings = 0;
            doc.ClearSelection2(true);
            doc.EditRebuild3();
            var saved = doc.Extension.SaveAs3(outputPath, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref errors, ref warnings);
            if (!saved || errors != 0 || warnings != 0 || !File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
            {
                throw DrawingFailure("SolidWorks 没有成功导出 DXF。请检查导出选项和工程图模板。", "SaveAs3 ok=" + saved + " errors=" + errors + " warnings=" + warnings + " exists=" + File.Exists(outputPath));
            }

            return new Dictionary<string, object>
            {
                { "target", "drawing" },
                { "format", "dxf" },
                { "path", outputPath },
                { "bytes", new FileInfo(outputPath).Length },
                { "exported", true },
                { "warnings", warnings }
            };
        }

    }
}
