using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.cosworks;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        private sealed class SimulationAccess
        {
            public ICosmosWorks CosmosWorks { get; set; }
            public ICWModelDoc ModelDoc { get; set; }
            public ICWStudyManager StudyManager { get; set; }
        }

        public object CreateSimulationStudy(CreateSimulationStudyRequest request)
        {
            return RunSimulationOperation(
                ErrorCodes.SimulationSetupFailed,
                "创建静力学研究失败，请检查名称和 Simulation 环境。",
                500,
                () =>
                {
                    if (request == null)
                    {
                        throw SimulationArgument("缺少静力学研究参数。", "request is null.");
                    }

                    var name = ValidateSimulationText(request.study_name, "study_name", 100);
                    var studyType = (request.study_type ?? "static").Trim().ToLowerInvariant();
                    if (studyType != "static")
                    {
                        throw SimulationArgument("study_type 只支持 static。", "study_type=" + request.study_type);
                    }

                    RequirePartDocument();
                    var access = RequireSimulationAccess();
                    if (FindSimulationStudy(access.StudyManager, name) != null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationStudyExists,
                            "同名静力学研究已经存在，请换一个名称。",
                            "study_name=" + name,
                            400);
                    }

                    int errors = 0;
                    var study = access.StudyManager.CreateNewStudy3(
                        name,
                        (int)swsAnalysisStudyType_e.swsAnalysisStudyTypeStatic,
                        0,
                        out errors);
                    if (errors != 0 || study == null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "SolidWorks 没有创建静力学研究，请检查研究名称和 Simulation 状态。",
                            "CreateNewStudy3 errors=" + errors,
                            500);
                    }

                    return new Dictionary<string, object>
                    {
                        { "study_name", study.Name },
                        { "study_type", "static" },
                        { "analysis_type_code", study.AnalysisType },
                        { "created", true }
                    };
                });
        }

        public object AssignSimulationMaterial(AssignSimulationMaterialRequest request)
        {
            return RunSimulationOperation(
                ErrorCodes.SimulationSetupFailed,
                "仿真材料没有分配成功，请检查材料库名称和材料名称。",
                500,
                () =>
                {
                    if (request == null)
                    {
                        throw SimulationArgument("缺少仿真材料参数。", "request is null.");
                    }

                    var studyName = ValidateSimulationText(request.study_name, "study_name", 100);
                    var materialName = ValidateSimulationText(request.material_name, "material_name", 160);
                    var libraryPath = ValidateSimulationText(
                        string.IsNullOrWhiteSpace(request.library_path) ? "solidworks materials" : request.library_path,
                        "library_path",
                        256);

                    RequirePartDocument();
                    var study = RequireSimulationStudy(studyName);
                    var solidManager = study.SolidManager;
                    if (solidManager == null || solidManager.ComponentCount <= 0)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "当前静力学研究没有可分配材料的实体。",
                            "Simulation SolidManager unavailable or has no components.",
                            500);
                    }

                    int componentError = 0;
                    var component = solidManager.GetComponentAt(0, out componentError);
                    if (componentError != 0 || component == null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "无法读取当前仿真实体，请检查模型和静力学研究。",
                            "GetComponentAt error=" + componentError,
                            500);
                    }

                    var result = solidManager.SetLibraryMaterialToAllBodiesByCompName(
                        component.ComponentName,
                        libraryPath,
                        materialName);
                    if (result != 0)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "SolidWorks Simulation 没有接受这个材料，请检查材料库和材料名称。",
                            "SetLibraryMaterialToAllBodiesByCompName result=" + result,
                            500);
                    }

                    var bodyCount = component.SolidBodyCount;
                    if (bodyCount <= 0)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "当前仿真实体没有可验证的实体材料。",
                            "SolidBodyCount=" + bodyCount,
                            500);
                    }

                    string verifiedName = null;
                    for (var index = 0; index < bodyCount; index++)
                    {
                        int bodyError = 0;
                        var body = component.GetSolidBodyAt(index, out bodyError);
                        var material = body == null || bodyError != 0 ? null : body.GetSolidBodyMaterial();
                        var actualName = material == null ? null : material.MaterialName;
                        if (string.IsNullOrWhiteSpace(actualName) ||
                            !string.Equals(actualName.Trim(), materialName, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new ApiException(
                                ErrorCodes.SimulationSetupFailed,
                                "仿真材料回读不一致，请确认材料库中存在这个材料。",
                                "Expected material=" + materialName + "; actual=" + (actualName ?? "null") + "; bodyError=" + bodyError,
                                500);
                        }

                        if (verifiedName == null)
                        {
                            verifiedName = actualName.Trim();
                        }
                    }

                    return new Dictionary<string, object>
                    {
                        { "study_name", study.Name },
                        { "material_name", materialName },
                        { "library_path", libraryPath },
                        { "applied", true },
                        { "verified_material_name", verifiedName }
                    };
                });
        }

        public object AddSimulationRestraint(AddSimulationRestraintRequest request)
        {
            return RunSimulationOperation(
                ErrorCodes.SimulationSetupFailed,
                "约束没有添加成功，请重新扫描面并检查静力学研究。",
                500,
                () =>
                {
                    if (request == null)
                    {
                        throw SimulationArgument("缺少约束参数。", "request is null.");
                    }

                    var studyName = ValidateSimulationText(request.study_name, "study_name", 100);
                    var restraintType = ResolveSimulationRestraintType(request.restraint_type);

                    var faceIds = ValidateSimulationFaceIds(request.face_ids);
                    var doc = RequirePartDocument();
                    var study = RequireSimulationStudy(studyName);
                    var loadsManager = study.LoadsAndRestraintsManager;
                    if (loadsManager == null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "无法读取载荷与约束管理器。",
                            "LoadsAndRestraintsManager is null.",
                            500);
                    }

                    var faces = ResolveSimulationFaces(doc, faceIds);
                    var restraintIndex = loadsManager.Count;
                    int errorCode = 0;
                    var restraint = loadsManager.AddRestraint(
                        restraintType.Code,
                        faces,
                        null,
                        out errorCode);
                    if (errorCode != 0 || restraint == null)
                    {
                        throw BuildSimulationRestraintFailure(restraintType, errorCode);
                    }

                    if (restraint.RestraintType != restraintType.Code)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "约束类型回读不一致，请重新扫描面后重试。",
                            "Requested restraint type=" + restraintType.Code + "; actual=" + restraint.RestraintType,
                            500);
                    }

                    return new Dictionary<string, object>
                    {
                        { "study_name", study.Name },
                        { "restraint_index", restraintIndex },
                        { "restraint_type", restraintType.Name },
                        { "face_ids", faceIds },
                        { "applied", true }
                    };
                });
        }

        public object AddSimulationForce(AddSimulationForceRequest request)
        {
            return RunSimulationOperation(
                ErrorCodes.SimulationSetupFailed,
                "力载荷没有添加成功，请重新扫描面并检查静力学研究。",
                500,
                () =>
                {
                    if (request == null)
                    {
                        throw SimulationArgument("缺少力载荷参数。", "request is null.");
                    }

                    var studyName = ValidateSimulationText(request.study_name, "study_name", 100);
                    var direction = (request.direction ?? "normal").Trim().ToLowerInvariant();
                    if (direction != "normal")
                    {
                        throw SimulationArgument("direction 只支持 normal。", "direction=" + request.direction);
                    }

                    ValidateSimulationPositive(request.magnitude_n, "magnitude_n", 1.0e12);
                    var faceIds = ValidateSimulationFaceIds(request.face_ids);
                    var doc = RequirePartDocument();
                    var study = RequireSimulationStudy(studyName);
                    var loadsManager = study.LoadsAndRestraintsManager;
                    if (loadsManager == null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "无法读取载荷与约束管理器。",
                            "LoadsAndRestraintsManager is null.",
                            500);
                    }

                    var faces = ResolveSimulationFaces(doc, faceIds);
                    var forceIndex = loadsManager.Count;
                    int errorCode = 0;
                    var force = loadsManager.AddForce3(
                        (int)swsForceType_e.swsForceTypeNormal,
                        0,
                        -1,
                        0,
                        0,
                        0,
                        null,
                        null,
                        false,
                        false,
                        0,
                        0,
                        0,
                        request.reverse ? -request.magnitude_n : request.magnitude_n,
                        new double[] { 1.0, 1.0, 1.0, 1.0, 1.0, 1.0 },
                        false,
                        false,
                        faces,
                        null,
                        false,
                        out errorCode);
                    if (errorCode != 0 || force == null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "SolidWorks Simulation 没有接受这个法向力。",
                            "AddForce3 error=" + errorCode,
                            500);
                    }

                    return new Dictionary<string, object>
                    {
                        { "study_name", study.Name },
                        { "force_index", forceIndex },
                        { "magnitude_n", Round(request.magnitude_n) },
                        { "direction", "normal" },
                        { "reverse", request.reverse },
                        { "face_ids", faceIds },
                        { "applied", true }
                    };
                });
        }

        public object AddSimulationGlobalForce(AddSimulationGlobalForceRequest request)
        {
            return RunSimulationOperation(
                ErrorCodes.SimulationSetupFailed,
                "全局方向力没有添加成功，请重新扫描面并检查静力学研究。",
                500,
                () =>
                {
                    if (request == null)
                    {
                        throw SimulationArgument("缺少全局方向力参数。", "request is null.");
                    }

                    var studyName = ValidateSimulationText(request.study_name, "study_name", 100);
                    ValidateSimulationGlobalForceComponents(
                        request.force_x_n,
                        request.force_y_n,
                        request.force_z_n);
                    var faceIds = ValidateSimulationFaceIds(request.face_ids);
                    var doc = RequirePartDocument();
                    var study = RequireSimulationStudy(studyName);
                    var loadsManager = study.LoadsAndRestraintsManager;
                    if (loadsManager == null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "无法读取载荷与约束管理器。",
                            "LoadsAndRestraintsManager is null.",
                            500);
                    }

                    var faces = ResolveSimulationFaces(doc, faceIds);
                    var useX = request.force_x_n != 0.0;
                    var useY = request.force_y_n != 0.0;
                    var useZ = request.force_z_n != 0.0;
                    var ucode = (useX ? 1 : 0) | (useY ? 2 : 0) | (useZ ? 4 : 0);
                    var comps = new double[]
                    {
                        request.force_x_n,
                        request.force_y_n,
                        request.force_z_n
                    };
                    var referenceGeometry = FindSimulationGlobalXYPlane(doc);
                    var forceIndex = loadsManager.Count;
                    int errorCode = 0;
                    var force = loadsManager.AddForce3(
                        (int)swsForceType_e.swsForceTypeForceOrMoment,
                        (int)swsSelectionType_e.swsSelectionFaceEdgeVertexPoint,
                        2,
                        0,
                        0,
                        0,
                        new double[0],
                        new double[0],
                        false,
                        false,
                        0,
                        0,
                        ucode,
                        0.0,
                        comps,
                        false,
                        false,
                        faces,
                        referenceGeometry,
                        false,
                        out errorCode);
                    if (errorCode != 0 || force == null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "SolidWorks Simulation 没有接受这个全局方向力。",
                            "AddForce3 error=" + errorCode,
                            500);
                    }

                    bool actualUseX;
                    bool actualUseY;
                    bool actualUseZ;
                    double actualX;
                    double actualY;
                    double actualZ;
                    force.GetForceComponentValues2(
                        out actualUseX,
                        out actualUseY,
                        out actualUseZ,
                        out actualX,
                        out actualY,
                        out actualZ);
                    if (force.ForceType != (int)swsForceType_e.swsForceTypeForceOrMoment ||
                        force.Unit != (int)swsForceUnit_e.swsForceUnitNOrNm ||
                        actualUseX != useX ||
                        actualUseY != useY ||
                        actualUseZ != useZ ||
                        Math.Abs(actualX - request.force_x_n) > 1e-6 ||
                        Math.Abs(actualY - request.force_y_n) > 1e-6 ||
                        Math.Abs(actualZ - request.force_z_n) > 1e-6)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "全局方向力回读不一致，请重新扫描面后重试。",
                            "Force readback type=" + force.ForceType +
                            "; unit=" + force.Unit +
                            "; components=" + actualX.ToString("G", CultureInfo.InvariantCulture) + "," +
                            actualY.ToString("G", CultureInfo.InvariantCulture) + "," +
                            actualZ.ToString("G", CultureInfo.InvariantCulture),
                            500);
                    }

                    return new Dictionary<string, object>
                    {
                        { "study_name", study.Name },
                        { "force_index", forceIndex },
                        { "force_x_n", Round(request.force_x_n) },
                        { "force_y_n", Round(request.force_y_n) },
                        { "force_z_n", Round(request.force_z_n) },
                        { "coordinate_system", "global" },
                        { "face_ids", faceIds },
                        { "applied", true }
                    };
                });
        }

        private static object FindSimulationGlobalXYPlane(IModelDoc2 doc)
        {
            var feature = doc.FirstFeature() as IFeature;
            while (feature != null)
            {
                if (string.Equals(feature.GetTypeName2(), "RefPlane", StringComparison.Ordinal))
                {
                    var referencePlane = feature.GetSpecificFeature2() as IRefPlane;
                    var transform = referencePlane == null ? null : referencePlane.Transform;
                    var axes = transform == null ? null : transform.ArrayData as double[];
                    if (axes != null &&
                        axes.Length >= 9 &&
                        Math.Abs(axes[0] - 1.0) < 1e-6 &&
                        Math.Abs(axes[1]) < 1e-6 &&
                        Math.Abs(axes[2]) < 1e-6 &&
                        Math.Abs(axes[3]) < 1e-6 &&
                        Math.Abs(axes[4] - 1.0) < 1e-6 &&
                        Math.Abs(axes[5]) < 1e-6 &&
                        Math.Abs(axes[6]) < 1e-6 &&
                        Math.Abs(axes[7]) < 1e-6 &&
                        Math.Abs(axes[8] - 1.0) < 1e-6)
                    {
                        doc.ClearSelection2(true);
                        if (!feature.Select2(false, 0))
                        {
                            break;
                        }

                        var selectionManager = doc.SelectionManager as ISelectionMgr;
                        var referenceGeometry = selectionManager == null
                            ? null
                            : selectionManager.GetSelectedObject6(1, -1);
                        doc.ClearSelection2(true);
                        if (referenceGeometry != null)
                        {
                            return referenceGeometry;
                        }

                        break;
                    }
                }

                feature = feature.GetNextFeature() as IFeature;
            }

            throw new ApiException(
                ErrorCodes.PlaneNotFound,
                "没有找到与全局 X、Y、Z 对齐的基准面，无法添加全局方向力。",
                "No reference plane aligned with global X, Y and Z was found.",
                400);
        }

        public object AddSimulationPressure(AddSimulationPressureRequest request)
        {
            return RunSimulationOperation(
                ErrorCodes.SimulationSetupFailed,
                "压力载荷没有添加成功，请重新扫描面并检查静力学研究。",
                500,
                () =>
                {
                    if (request == null)
                    {
                        throw SimulationArgument("缺少压力载荷参数。", "request is null.");
                    }

                    var studyName = ValidateSimulationText(request.study_name, "study_name", 100);
                    var direction = (request.direction ?? "normal").Trim().ToLowerInvariant();
                    if (direction != "normal")
                    {
                        throw SimulationArgument("direction 只支持 normal。", "direction=" + request.direction);
                    }

                    ValidateSimulationPositive(request.pressure_mpa, "pressure_mpa", 1.0e9);
                    var faceIds = ValidateSimulationFaceIds(request.face_ids);
                    var doc = RequirePartDocument();
                    var study = RequireSimulationStudy(studyName);
                    var loadsManager = study.LoadsAndRestraintsManager;
                    if (loadsManager == null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "无法读取载荷与约束管理器。",
                            "LoadsAndRestraintsManager is null.",
                            500);
                    }

                    var faces = ResolveSimulationFaces(doc, faceIds);
                    var pressureIndex = loadsManager.Count;
                    int errorCode = 0;
                    var pressure = loadsManager.AddPressure(
                        (int)swsPressureType_e.swsPressureTypeNormal,
                        faces,
                        null,
                        out errorCode);
                    if (errorCode != 0 || pressure == null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "SolidWorks Simulation 没有接受这个法向压力。",
                            "AddPressure error=" + errorCode,
                            500);
                    }

                    var signedPressureMpa = request.reverse ? -request.pressure_mpa : request.pressure_mpa;
                    var pressurePa = signedPressureMpa * MpaToPa;
                    pressure.PressureBeginEdit();
                    pressure.Unit = (int)swsStrengthUnit_e.swsStrengthUnitPascal;
                    pressure.Value = pressurePa;

                    var endError = pressure.PressureEndEdit();
                    if (endError != (int)swsPressureEndEditError_e.swsPressureEndEditErrorSuccessful)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "压力载荷没有保存成功，请检查面选择和压力参数。",
                            "PressureEndEdit error=" + endError,
                            500);
                    }

                    if (pressure.Unit != (int)swsStrengthUnit_e.swsStrengthUnitPascal ||
                        Math.Abs(pressure.Value - pressurePa) > 1e-6)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSetupFailed,
                            "压力载荷数值没有保存成功，请检查面选择和压力参数。",
                            "Pressure readback unit=" + pressure.Unit + "; value=" + pressure.Value,
                            500);
                    }

                    return new Dictionary<string, object>
                    {
                        { "study_name", study.Name },
                        { "pressure_index", pressureIndex },
                        { "pressure_mpa", Round(request.pressure_mpa) },
                        { "direction", "normal" },
                        { "reverse", request.reverse },
                        { "face_ids", faceIds },
                        { "applied", true }
                    };
                });
        }

        public object CreateSimulationMesh(CreateSimulationMeshRequest request)
        {
            return RunSimulationOperation(
                ErrorCodes.SimulationMeshFailed,
                "网格划分失败，请检查单元尺寸、模型几何和静力学研究。",
                500,
                () =>
                {
                    if (request == null)
                    {
                        throw SimulationArgument("缺少网格参数。", "request is null.");
                    }

                    var studyName = ValidateSimulationText(request.study_name, "study_name", 100);
                    ValidateSimulationMeshSizes(request.element_size_mm, request.tolerance_mm);
                    RequirePartDocument();
                    var study = RequireSimulationStudy(studyName);
                    var mesh = study.Mesh;
                    if (mesh == null)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationMeshFailed,
                            "无法读取静力学研究的网格对象。",
                            "study.Mesh is null.",
                            500);
                    }

                    var elementSize = request.element_size_mm;
                    var tolerance = request.tolerance_mm;
                    if (elementSize == 0.0 && tolerance == 0.0)
                    {
                        mesh.GetDefaultElementSizeAndTolerance(
                            (int)swsLinearUnit_e.swsLinearUnitMillimeters,
                            out elementSize,
                            out tolerance);
                    }

                    var meshResult = study.CreateMesh(
                        (int)swsLinearUnit_e.swsLinearUnitMillimeters,
                        elementSize,
                        tolerance);
                    mesh = study.Mesh;
                    if (meshResult != 0 ||
                        mesh == null ||
                        mesh.MeshState != (int)swsMeshState_e.swsMeshStateExistsAndCurrent ||
                        mesh.IsMeshFailed2 ||
                        mesh.NodeCount <= 0 ||
                        mesh.ElementCount <= 0)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationMeshFailed,
                            "SolidWorks Simulation 没有生成可用网格，请调整尺寸或检查几何。",
                            "CreateMesh result=" + meshResult +
                            "; state=" + (mesh == null ? -1 : mesh.MeshState) +
                            "; failed=" + (mesh != null && mesh.IsMeshFailed2),
                            500);
                    }

                    var jacobianRatio = mesh.GetWorstJacobianRatio();
                    if (double.IsNaN(jacobianRatio) || double.IsInfinity(jacobianRatio))
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationMeshFailed,
                            "网格质量读数无效，请检查网格尺寸。",
                            "GetWorstJacobianRatio returned a non-finite value.",
                            500);
                    }

                    return new Dictionary<string, object>
                    {
                        { "study_name", study.Name },
                        { "mesh_created", true },
                        { "element_size_mm", Round(elementSize) },
                        { "tolerance_mm", Round(tolerance) },
                        { "node_count", mesh.NodeCount },
                        { "element_count", mesh.ElementCount },
                        { "worst_jacobian_ratio", Round(jacobianRatio) }
                    };
                });
        }

        public object RunSimulationStudy(RunSimulationStudyRequest request)
        {
            return RunSimulationOperation(
                ErrorCodes.SimulationSolveFailed,
                "求解失败，请检查材料、约束、载荷和网格后重试。",
                500,
                () =>
                {
                    if (request == null)
                    {
                        throw SimulationArgument("缺少求解参数。", "request is null.");
                    }

                    var studyName = ValidateSimulationText(request.study_name, "study_name", 100);
                    RequirePartDocument();
                    var study = RequireSimulationStudy(studyName);
                    var mesh = study.Mesh;
                    if (mesh == null ||
                        mesh.MeshState != (int)swsMeshState_e.swsMeshStateExistsAndCurrent ||
                        mesh.IsMeshFailed2)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationMeshFailed,
                            "当前没有可用网格，请先生成或重新生成网格。",
                            "Mesh is missing, outdated, or failed before RunAnalysis.",
                            400);
                    }

                    var watch = Stopwatch.StartNew();
                    var solverCode = study.RunAnalysis();
                    watch.Stop();
                    if (solverCode != 0)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSolveFailed,
                            "SolidWorks Simulation 求解没有成功，请检查约束、载荷、材料和网格。",
                            "RunAnalysis error=" + solverCode,
                            500);
                    }

                    var results = study.Results;
                    var stepCount = results == null ? 0 : results.GetMaximumAvailableSteps();
                    if (stepCount <= 0)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationSolveFailed,
                            "求解程序已结束，但没有可读取的结果，请重新检查设置再求解。",
                            "study.Results is null or has no available steps.",
                            500);
                    }

                    return new Dictionary<string, object>
                    {
                        { "study_name", study.Name },
                        { "solved", true },
                        { "solver_code", solverCode },
                        { "elapsed_ms", watch.ElapsedMilliseconds }
                    };
                });
        }

        public object GetSimulationResults(GetSimulationResultsRequest request)
        {
            return RunSimulationOperation(
                ErrorCodes.SimulationResultsUnavailable,
                "读取仿真结果失败，请确认研究已经成功求解。",
                400,
                () =>
                {
                    if (request == null)
                    {
                        throw SimulationArgument("缺少结果查询参数。", "request is null.");
                    }

                    var studyName = ValidateSimulationText(request.study_name, "study_name", 100);
                    if (request.step <= 0)
                    {
                        throw SimulationArgument("step 必须是正整数。", "step=" + request.step);
                    }

                    RequirePartDocument();
                    var study = RequireSimulationStudy(studyName);
                    var results = study.Results;
                    var stepCount = results == null ? 0 : results.GetMaximumAvailableSteps();
                    if (stepCount <= 0)
                    {
                        throw new ApiException(
                            ErrorCodes.SimulationResultsUnavailable,
                            "这个研究还没有可读取的结果，请先求解。",
                            "study.Results is null or has no available steps.",
                            400);
                    }

                    if (request.step > stepCount)
                    {
                        throw new ApiException(
                            ErrorCodes.InvalidArgument,
                            "step 超出可用结果步数。",
                            "step=" + request.step + "; stepCount=" + stepCount,
                            400);
                    }

                    var stressComponent = ResolveSimulationStressComponent(request.stress_component);
                    var displacementComponent = ResolveSimulationDisplacementComponent(request.displacement_component);
                    int stressError = 0;
                    var stressValues = results.GetMinMaxStress(
                        stressComponent.Code,
                        0,
                        request.step,
                        null,
                        (int)swsStrengthUnit_e.swsStrengthUnitPascal,
                        out stressError);
                    var stress = ReadSimulationExtrema(stressValues, stressError, "GetMinMaxStress");

                    int displacementError = 0;
                    var displacementValues = results.GetMinMaxDisplacement(
                        displacementComponent.Code,
                        request.step,
                        null,
                        (int)swsLinearUnit_e.swsLinearUnitMeters,
                        out displacementError);
                    var displacement = ReadSimulationExtrema(
                        displacementValues,
                        displacementError,
                        "GetMinMaxDisplacement");

                    var response = new Dictionary<string, object>
                    {
                        { "study_name", study.Name },
                        { "step", request.step },
                        { "step_count", stepCount },
                        { "stress_component", stressComponent.Name },
                        { "min_stress_mpa", Round(stress[0] * 0.000001) },
                        { "max_stress_mpa", Round(stress[1] * 0.000001) },
                        { "displacement_component", displacementComponent.Name },
                        { "min_displacement_mm", Round(displacement[0] * MToMm) },
                        { "max_displacement_mm", Round(displacement[1] * MToMm) },
                        { "stress_unit", "MPa" },
                        { "displacement_unit", "mm" },
                        { "coordinate_system", "global" }
                    };
                    if (stressComponent.Name == "von_mises")
                    {
                        response["min_von_mises_mpa"] = response["min_stress_mpa"];
                        response["max_von_mises_mpa"] = response["max_stress_mpa"];
                    }

                    if (displacementComponent.Name == "resultant")
                    {
                        response["min_resultant_displacement_mm"] = response["min_displacement_mm"];
                        response["max_resultant_displacement_mm"] = response["max_displacement_mm"];
                    }

                    return response;
                });
        }

        private sealed class SimulationResultComponent
        {
            public string Name { get; set; }
            public int Code { get; set; }
        }

        private sealed class SimulationRestraintType
        {
            public string Name { get; set; }
            public int Code { get; set; }
        }

        private static SimulationRestraintType ResolveSimulationRestraintType(string value)
        {
            var name = (value ?? "fixed").Trim().ToLowerInvariant();
            switch (name)
            {
                case "fixed":
                    return new SimulationRestraintType
                    {
                        Name = name,
                        Code = (int)swsRestraintType_e.swsRestraintTypeFixed
                    };
                case "roller":
                    return new SimulationRestraintType
                    {
                        Name = name,
                        Code = (int)swsRestraintType_e.swsRestraintTypeRoller
                    };
                case "symmetric":
                    return new SimulationRestraintType
                    {
                        Name = name,
                        Code = (int)swsRestraintType_e.swsRestraintTypeSymmetric
                    };
                case "hinge":
                    return new SimulationRestraintType
                    {
                        Name = name,
                        Code = (int)swsRestraintType_e.swsRestraintTypeHinge
                    };
                default:
                    throw SimulationArgument(
                        "restraint_type 只支持 fixed、roller、symmetric、hinge。",
                        "restraint_type=" + value);
            }
        }

        private static ApiException BuildSimulationRestraintFailure(
            SimulationRestraintType restraintType,
            int errorCode)
        {
            if (errorCode == 2)
            {
                var message = restraintType.Name == "roller"
                    ? "滚轮/滑动约束只能施加在平面面上，请重新扫描面后选择平面面。"
                    : restraintType.Name == "symmetric"
                        ? "对称约束只能施加在平面面上，请重新扫描面后选择平面面。"
                        : "该约束只能施加在平面面上，请重新扫描面后选择平面面。";
                return new ApiException(
                    ErrorCodes.InvalidArgument,
                    message,
                    "AddRestraint error=" + errorCode,
                    400);
            }

            if (errorCode == 3)
            {
                return new ApiException(
                    ErrorCodes.InvalidArgument,
                    "铰接约束只能施加在圆柱面上，请重新扫描面后选择圆柱面。",
                    "AddRestraint error=" + errorCode,
                    400);
            }

            if (errorCode == 1 || errorCode == 10)
            {
                return new ApiException(
                    ErrorCodes.InvalidArgument,
                    "没有可用于该约束的有效面，请重新扫描模型后重试。",
                    "AddRestraint error=" + errorCode,
                    400);
            }

            if (errorCode == 13)
            {
                return new ApiException(
                    ErrorCodes.InvalidArgument,
                    "约束类型不受支持，请使用 fixed、roller、symmetric 或 hinge。",
                    "AddRestraint error=" + errorCode,
                    400);
            }

            if (errorCode == 14)
            {
                return new ApiException(
                    ErrorCodes.InvalidArgument,
                    "当前几何无法施加该约束，请确认所选面类型和约束类型。",
                    "AddRestraint error=" + errorCode,
                    400);
            }

            return new ApiException(
                ErrorCodes.SimulationSetupFailed,
                "SolidWorks Simulation 没有接受这组约束。",
                "AddRestraint error=" + errorCode,
                500);
        }

        private static SimulationResultComponent ResolveSimulationStressComponent(string value)
        {
            var name = string.IsNullOrWhiteSpace(value) ? "von_mises" : value.Trim().ToLowerInvariant();
            switch (name)
            {
                case "von_mises":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentVON };
                case "sx":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentSX };
                case "sy":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentSY };
                case "sz":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentSZ };
                case "txy":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentTXY };
                case "txz":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentTXZ };
                case "tyz":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentTYZ };
                case "p1":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentP1 };
                case "p2":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentP2 };
                case "p3":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentP3 };
                case "int":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentINT };
                case "tri":
                    return new SimulationResultComponent { Name = name, Code = (int)swsStressComponent_e.swsStressComponentTRI };
                default:
                    throw SimulationArgument(
                        "stress_component 不受支持。",
                        "stress_component=" + value + "; allowed=von_mises,sx,sy,sz,txy,txz,tyz,p1,p2,p3,int,tri");
            }
        }

        private static SimulationResultComponent ResolveSimulationDisplacementComponent(string value)
        {
            var name = string.IsNullOrWhiteSpace(value) ? "resultant" : value.Trim().ToLowerInvariant();
            switch (name)
            {
                case "resultant":
                    return new SimulationResultComponent
                    {
                        Name = name,
                        Code = (int)swsDisplacementComponent_e.swsDisplacementComponentURES
                    };
                case "ux":
                    return new SimulationResultComponent { Name = name, Code = (int)swsDisplacementComponent_e.swsDisplacementComponentUX };
                case "uy":
                    return new SimulationResultComponent { Name = name, Code = (int)swsDisplacementComponent_e.swsDisplacementComponentUY };
                case "uz":
                    return new SimulationResultComponent { Name = name, Code = (int)swsDisplacementComponent_e.swsDisplacementComponentUZ };
                default:
                    throw SimulationArgument(
                        "displacement_component 不受支持。",
                        "displacement_component=" + value + "; allowed=resultant,ux,uy,uz");
            }
        }

        private static object RunSimulationOperation(
            string errorCode,
            string message,
            int statusCode,
            Func<object> action)
        {
            try
            {
                return action();
            }
            catch (ApiException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ApiException(
                    errorCode,
                    message,
                    ex.GetType().Name + ": " + ex.Message,
                    statusCode);
            }
        }

        private static ApiException SimulationArgument(string message, string detail)
        {
            return new ApiException(ErrorCodes.InvalidArgument, message, detail, 400);
        }

        private static string ValidateSimulationText(string value, string name, int maxLength)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length < 1 ||
                text.Length > maxLength ||
                text.IndexOfAny(new[] { '\r', '\n', '\t', '\0' }) >= 0)
            {
                throw SimulationArgument(
                    name + " 必须是 1 到 " + maxLength + " 个字符的单行文本。",
                    name + " is empty, too long, or contains control characters.");
            }

            return text;
        }

        private static List<int> ValidateSimulationFaceIds(List<int> faceIds)
        {
            if (faceIds == null || faceIds.Count < 1 || faceIds.Count > 100)
            {
                throw SimulationArgument(
                    "face_ids 必须包含 1 到 100 个面编号。",
                    "face_ids is null, empty, or contains more than 100 items.");
            }

            var result = new List<int>(faceIds.Count);
            var seen = new HashSet<int>();
            foreach (var faceId in faceIds)
            {
                if (faceId <= 0)
                {
                    throw SimulationArgument("face_ids 只能包含正整数。", "face_id=" + faceId);
                }

                if (!seen.Add(faceId))
                {
                    throw SimulationArgument("face_ids 不能包含重复的面编号。", "duplicate face_id=" + faceId);
                }

                result.Add(faceId);
            }

            return result;
        }

        private static void ValidateSimulationPositive(double value, string name, double maximum)
        {
            if (double.IsNaN(value) ||
                double.IsInfinity(value) ||
                value <= 0.0 ||
                value > maximum)
            {
                throw SimulationArgument(
                    name + " 必须在 0 到 " + maximum.ToString("G", CultureInfo.InvariantCulture) + " 之间且大于 0。",
                    name + "=" + value);
            }
        }

        private static void ValidateSimulationGlobalForceComponents(
            double forceX,
            double forceY,
            double forceZ)
        {
            if (double.IsNaN(forceX) ||
                double.IsInfinity(forceX) ||
                double.IsNaN(forceY) ||
                double.IsInfinity(forceY) ||
                double.IsNaN(forceZ) ||
                double.IsInfinity(forceZ) ||
                Math.Abs(forceX) > 1.0e12 ||
                Math.Abs(forceY) > 1.0e12 ||
                Math.Abs(forceZ) > 1.0e12)
            {
                throw SimulationArgument(
                    "force_x_n、force_y_n 和 force_z_n 必须是有限数，且绝对值不超过 1e12。",
                    "force_x_n=" + forceX + "; force_y_n=" + forceY + "; force_z_n=" + forceZ);
            }

            if (forceX == 0.0 && forceY == 0.0 && forceZ == 0.0)
            {
                throw SimulationArgument(
                    "force_x_n、force_y_n 和 force_z_n 不能同时为 0。",
                    "force_x_n=0; force_y_n=0; force_z_n=0");
            }
        }

        private static void ValidateSimulationMeshSizes(double elementSize, double tolerance)
        {
            if (double.IsNaN(elementSize) ||
                double.IsInfinity(elementSize) ||
                double.IsNaN(tolerance) ||
                double.IsInfinity(tolerance) ||
                elementSize < 0.0 ||
                tolerance < 0.0 ||
                elementSize > 1.0e9 ||
                tolerance > 1.0e9)
            {
                throw SimulationArgument(
                    "element_size_mm 和 tolerance_mm 必须是有限的非负数，且不超过 1e9 mm。",
                    "element_size_mm=" + elementSize + "; tolerance_mm=" + tolerance);
            }

            if ((elementSize == 0.0) != (tolerance == 0.0))
            {
                throw SimulationArgument(
                    "element_size_mm 和 tolerance_mm 必须同时为 0 使用自动网格，或同时大于 0 使用自定义网格。",
                    "element_size_mm=" + elementSize + "; tolerance_mm=" + tolerance);
            }
        }

        private SimulationAccess RequireSimulationAccess()
        {
            ICwAddincallback callback = null;
            try
            {
                callback = _swApp.GetAddInObject("SldWorks.Simulation") as ICwAddincallback;
            }
            catch (Exception ex)
            {
                AddinLog.Error("Failed to query SolidWorks Simulation add-in object.", ex);
            }

            if (callback == null)
            {
                var executablePath = _swApp.GetExecutablePath();
                var installDirectory = string.IsNullOrWhiteSpace(executablePath)
                    ? null
                    : executablePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                        ? Path.GetDirectoryName(executablePath)
                        : executablePath;
                var addInPath = string.IsNullOrWhiteSpace(installDirectory)
                    ? null
                    : Path.Combine(installDirectory, "Simulation", "cosworks.dll");
                if (!string.IsNullOrWhiteSpace(addInPath) && File.Exists(addInPath))
                {
                    try
                    {
                        _swApp.LoadAddIn(addInPath);
                    }
                    catch (Exception ex)
                    {
                        AddinLog.Error("Failed to load SolidWorks Simulation add-in.", ex);
                    }

                    try
                    {
                        callback = _swApp.GetAddInObject("SldWorks.Simulation") as ICwAddincallback;
                    }
                    catch (Exception ex)
                    {
                        AddinLog.Error("Failed to query SolidWorks Simulation after loading.", ex);
                    }
                }
            }

            ICosmosWorks cosmosWorks = null;
            try
            {
                cosmosWorks = callback == null ? null : callback.CosmosWorks;
            }
            catch (Exception ex)
            {
                throw new ApiException(
                    ErrorCodes.SimulationUnavailable,
                    "SolidWorks Simulation 当前不可用，请检查安装、加载项和许可证。",
                    "CosmosWorks getter failed: " + ex.Message,
                    503);
            }

            ICWModelDoc simulationDocument = null;
            ICWStudyManager studyManager = null;
            try
            {
                simulationDocument = cosmosWorks == null ? null : cosmosWorks.ActiveDoc;
                studyManager = simulationDocument == null ? null : simulationDocument.StudyManager;
            }
            catch (Exception ex)
            {
                throw new ApiException(
                    ErrorCodes.SimulationUnavailable,
                    "SolidWorks Simulation 当前无法连接活动零件，请检查加载项和许可证。",
                    "CosmosWorks.ActiveDoc getter failed: " + ex.Message,
                    503);
            }

            if (cosmosWorks == null || simulationDocument == null || studyManager == null)
            {
                throw new ApiException(
                    ErrorCodes.SimulationUnavailable,
                    "SolidWorks Simulation 当前不可用，请确认已安装并启用 Simulation，并检查许可证。",
                    "Simulation add-in, active document, or study manager is unavailable.",
                    503);
            }

            return new SimulationAccess
            {
                CosmosWorks = cosmosWorks,
                ModelDoc = simulationDocument,
                StudyManager = studyManager
            };
        }

        private static CWStudy FindSimulationStudy(ICWStudyManager manager, string studyName)
        {
            for (var index = 0; index < manager.StudyCount; index++)
            {
                var study = manager.GetStudy(index);
                if (study != null && string.Equals(study.Name, studyName, StringComparison.Ordinal))
                {
                    return study;
                }
            }

            return null;
        }

        private CWStudy RequireSimulationStudy(string studyName)
        {
            var access = RequireSimulationAccess();
            var study = FindSimulationStudy(access.StudyManager, studyName);
            if (study == null)
            {
                throw new ApiException(
                    ErrorCodes.SimulationStudyNotFound,
                    "找不到这个静力学研究，请先创建或确认研究名称。",
                    "study_name=" + studyName,
                    400);
            }

            return study;
        }

        private object[] ResolveSimulationFaces(IModelDoc2 doc, List<int> faceIds)
        {
            doc.ClearSelection2(true);
            try
            {
                SelectFaces(doc, faceIds);
                return faceIds.Select(faceId => (object)GetCachedFace(doc, faceId)).ToArray();
            }
            finally
            {
                doc.ClearSelection2(true);
            }
        }

        private static double[] ReadSimulationExtrema(object rawValues, int errorCode, string operation)
        {
            if (errorCode != 0)
            {
                throw new ApiException(
                    ErrorCodes.SimulationResultsUnavailable,
                    "读取仿真结果失败，请确认求解成功且结果仍然可用。",
                    operation + " error=" + errorCode,
                    400);
            }

            var values = rawValues as Array;
            if (values == null || values.Length < 4)
            {
                throw new ApiException(
                    ErrorCodes.SimulationResultsUnavailable,
                    "仿真结果数据不完整，请重新求解后再读取。",
                    operation + " did not return at least four values.",
                    400);
            }

            var minimum = Convert.ToDouble(values.GetValue(1), CultureInfo.InvariantCulture);
            var maximum = Convert.ToDouble(values.GetValue(3), CultureInfo.InvariantCulture);
            if (double.IsNaN(minimum) ||
                double.IsInfinity(minimum) ||
                double.IsNaN(maximum) ||
                double.IsInfinity(maximum))
            {
                throw new ApiException(
                    ErrorCodes.SimulationResultsUnavailable,
                    "仿真结果包含无效数值，请重新求解。",
                    operation + " returned non-finite minimum or maximum.",
                    400);
            }

            return new[] { minimum, maximum };
        }
    }
}
