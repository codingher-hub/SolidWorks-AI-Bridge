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
        public object SetAssemblyLightweight(SetLightweightRequest request)
        {
            var mode = ValidateLightweightMode(request.mode);
            var doc = RequireAssemblyDocument();
            var assembly = (IAssemblyDoc)doc;
            var names = ValidateComponentNames(request.component_names, false);
            var leaves = ResolveLightweightTargets(assembly, names);
            var state = mode == "lightweight"
                ? (int)swComponentSuppressionState_e.swComponentLightweight
                : (int)swComponentSuppressionState_e.swComponentFullyResolved;
            var results = ApplyComponentState(doc, leaves, state);
            doc.EditRebuild3();
            doc.ClearSelection2(true);
            var statuses = CollectComponentStatuses(assembly);
            return new Dictionary<string, object>
            {
                { "mode", mode },
                { "changed", results.Count > 0 },
                { "target_count", leaves.Count },
                { "targets", results },
                { "component_names", names },
                { "component_count", statuses.Count },
                { "components", statuses }
            };
        }

        private static string ValidateLightweightMode(string mode)
        {
            var normalized = (mode ?? "lightweight").Trim().ToLowerInvariant();
            if (normalized != "lightweight" && normalized != "resolved")
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "mode 只支持 lightweight 或 resolved。",
                    "mode=" + mode,
                    400);
            }

            return normalized;
        }

        private static List<IComponent2> ResolveLightweightTargets(
            IAssemblyDoc assembly,
            List<string> names)
        {
            var components = FindComponents(assembly, names);
            if (names.Count > 0 && components.Count != names.Count)
            {
                throw new ApiException(
                    ErrorCodes.FeatureNotFound,
                    "有零部件没有找到，请确认名称来自当前装配体。",
                    "requested=" + names.Count + " found=" + components.Count,
                    400);
            }

            var leaves = new List<IComponent2>();
            foreach (var component in components)
            {
                CollectLeafComponents(component, leaves);
            }

            return leaves;
        }

        private List<Dictionary<string, object>> ApplyComponentState(
            IModelDoc2 doc,
            List<IComponent2> leaves,
            int state)
        {
            var results = new List<Dictionary<string, object>>();
            var featureManager = doc.FeatureManager;
            var treeEnabled = featureManager.EnableFeatureTree;
            featureManager.EnableFeatureTree = false;
            try
            {
                foreach (var leaf in leaves)
                {
                    CloseLeafPart(leaf);
                    var status = leaf.SetSuppression2(state);
                    results.Add(new Dictionary<string, object>
                    {
                        { "component_name", leaf.Name2 },
                        { "resolve_status", status },
                        { "suppression", leaf.GetSuppression2() }
                    });
                }
            }
            finally
            {
                featureManager.EnableFeatureTree = treeEnabled;
            }

            return results;
        }

        private void CloseLeafPart(IComponent2 leaf)
        {
            var leafModel = leaf.GetModelDoc2() as IModelDoc2;
            if (leafModel == null ||
                leafModel.GetType() != (int)swDocumentTypes_e.swDocPART)
            {
                return;
            }

            try
            {
                _swApp.CloseDoc(leafModel.GetTitle());
            }
            catch (Exception ex)
            {
                AddinLog.Error("Failed to close lightweight component document.", ex);
            }
        }

        private static List<Dictionary<string, object>> CollectComponentStatuses(IAssemblyDoc assembly)
        {
            var statuses = new List<Dictionary<string, object>>();
            foreach (var component in FindComponents(assembly, null))
            {
                CollectComponentStatuses(component, null, 0, statuses);
            }

            return statuses;
        }
    }
}
