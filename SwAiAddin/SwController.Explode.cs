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

        public object ExplodeAssembly(ExplodeAssemblyRequest request)
        {
            var doc = RequireAssemblyDocument();
            var assembly = (IAssemblyDoc)doc;
            var mode = (request.mode ?? "auto").Trim().ToLowerInvariant();
            var exploded = mode == "auto"
                ? assembly.AutoExplode()
                : mode == "step"
                    ? CreateExplodeStep(doc, assembly, request)
                    : throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "mode 只支持 auto 或 step。",
                        "mode=" + request.mode,
                        400);

            var names = GetExplodedViewNames(assembly);
            var view = names.Count == 0 ? null : names[names.Count - 1];
            if (exploded && view != null)
            {
                assembly.ShowExploded2(true, view);
                assembly.ViewExplodeAssembly();
            }
            else if (!exploded)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "自动爆炸失败，请检查装配体的配合状态。",
                    "IAssemblyDoc.AutoExplode returned false.",
                    500);
            }

            var config = doc.ConfigurationManager.ActiveConfiguration as IConfiguration;
            var stepCount = config == null ? 0 : config.GetNumberOfExplodeSteps();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "mode", mode },
                { "exploded", exploded },
                { "exploded_view_name", view },
                { "exploded_view_count", names.Count },
                { "explode_step_count", stepCount },
                { "component_names", GetComponentNames(FindComponents(assembly, request.component_names)) }
            };
        }

        private static bool CreateExplodeStep(
            IModelDoc2 doc,
            IAssemblyDoc assembly,
            ExplodeAssemblyRequest request)
        {
            ValidatePositive(request.distance_mm, "distance_mm");
            ValidateFinite(request.rotation_deg, "rotation_deg");
            if (request.rotation_deg < 0.0 || request.rotation_deg > 360.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "rotation_deg 必须在 0 到 360 度之间。",
                    "rotation_deg=" + request.rotation_deg,
                    400);
            }

            var viewName = EnsureExplodedView(assembly);
            assembly.ShowExploded2(true, viewName);
            var components = FindComponents(assembly, request.component_names);
            if (components.Count == 0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "没有找到要爆炸的零部件。",
                    "component_names produced no components.",
                    400);
            }

            SelectComponents(doc, components);
            AddExplodeStep(doc, request);
            doc.EditRebuild3();
            return true;
        }

        private static string EnsureExplodedView(IAssemblyDoc assembly)
        {
            var viewNames = GetExplodedViewNames(assembly);
            if (viewNames.Count == 0)
            {
                assembly.CreateExplodedView();
                viewNames = GetExplodedViewNames(assembly);
            }

            if (viewNames.Count == 0)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "无法创建爆炸视图。",
                    "GetExplodedViewNames returned no names after CreateExplodedView.",
                    500);
            }

            return viewNames[viewNames.Count - 1];
        }

        private static void AddExplodeStep(IModelDoc2 doc, ExplodeAssemblyRequest request)
        {
            var configuration = doc.ConfigurationManager.ActiveConfiguration as IConfiguration;
            if (configuration == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "无法读取当前装配配置。",
                    "ActiveConfiguration returned null.",
                    500);
            }

            var error = 0;
            var step = configuration.AddExplodeStep2(
                request.distance_mm * MmToM,
                MapExplodeDirection(request.direction),
                request.reverse,
                request.rotation_deg * DegToRad,
                -1,
                false,
                request.rotate_about_origin,
                request.auto_space,
                out error) as IExplodeStep;

            if (step == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "创建爆炸步骤失败，请检查零部件和爆炸方向。",
                    "AddExplodeStep2 returned null, error=" + error,
                    500);
            }
        }

        public object CollapseExploded()
        {
            var doc = RequireAssemblyDocument();
            var assembly = (IAssemblyDoc)doc;
            assembly.ViewCollapseAssembly();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "collapsed", true }
            };
        }

    }
}
