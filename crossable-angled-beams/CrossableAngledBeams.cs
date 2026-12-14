using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace crossable_angled_beams
{
    [BepInPlugin("redivous.crossable-angled-beams", "Crossable Angled Beams", "1.0.1")]
    public class CrossableAngledBeamsPlugin : BaseUnityPlugin
    {
        const float SamePlace = 0.05f;

        public static ManualLogSource Log;
        public static ConfigEntry<bool> Enabled;

        static FieldInfo _ghostField;
        static MethodInfo _getSnapPoints;
        static bool _failedOnce;

        public void Awake()
        {
            Log = Logger;

            Enabled = Config.Bind("General", "Enabled", true, "Enable or disable custom snapping.");
            _ghostField = AccessTools.Field(typeof(Player), "m_placementGhost");
            _getSnapPoints = AccessTools.Method(typeof(Piece), "GetSnapPoints",
                new[] { typeof(List<Transform>) });

            var harmony = new Harmony("redivous.crossable-angled-beams");
            harmony.PatchAll();
            Logger.LogInfo("[CrossableAngledBeams] loaded!");
        }
        [HarmonyPatch(typeof(Player), "IsOverlappingOtherPiece")]
        static class OverlapPatch
        {
            static bool Prefix(Player __instance, Vector3 p, Quaternion rotation,
                string pieceName, List<Piece> pieces,
                bool allowRotatedOverlap, ref bool __result)
            {
                if (!pieceName.Contains("beam")) return true;
                if (!CrossableAngledBeamsPlugin.Enabled.Value) return true;

                try
                {
                    GameObject ghost = CrossableAngledBeamsPlugin._ghostField.GetValue(__instance) as GameObject;
                    Piece ghostPiece = ghost?.GetComponent<Piece>();
                    if (ghostPiece == null || pieces == null) return true;
                    List<Vector3> ghostSnaps = null;
                    __result = false;
                    foreach (Piece existing in pieces)
                    {
                        if (Vector3.Distance(p, existing.transform.position) >= CrossableAngledBeamsPlugin.SamePlace)
                            continue;
                        if (!existing.gameObject.name.Contains(pieceName))
                            continue;

                        if (ghostSnaps == null)
                        {
                            Vector3 move = p - ghost.transform.position;
                            ghostSnaps = new List<Vector3>();
                            List<Transform> ghostSnapList = new List<Transform>();
                            CrossableAngledBeamsPlugin._getSnapPoints.Invoke(ghostPiece, new object[] { ghostSnapList });
                            foreach (Transform t in ghostSnapList)
                                ghostSnaps.Add(t.position + move);
                        }
                        List<Vector3> existingSnaps = new List<Vector3>();
                        List<Transform> existingSnapList = new List<Transform>();
                        CrossableAngledBeamsPlugin._getSnapPoints.Invoke(existing, new object[] { existingSnapList });
                        foreach (Transform t in existingSnapList)
                            existingSnaps.Add(t.position);
                        if (IsDuplicate(ghostSnaps, existingSnaps))
                        {
                            __result = true;
                            break;
                        }
                    }
                    return false;
                }
                catch (Exception e)
                {
                    if (!CrossableAngledBeamsPlugin._failedOnce)
                    {
                        CrossableAngledBeamsPlugin._failedOnce = true;
                        CrossableAngledBeamsPlugin.Log.LogError($"[CrossableAngledBeams] Error, falling back to vanilla: " + e.Message);
                    }
                    return true;
                }
            }
            static bool IsDuplicate(List<Vector3> ghostSnaps, List<Vector3> existingSnaps)
            {
                if (ghostSnaps.Count == 0 || existingSnaps.Count == 0)
                    return true;
                foreach (Vector3 g in ghostSnaps)
                {
                    bool found = false;
                    foreach (Vector3 e in existingSnaps)
                    {
                        if (Vector3.Distance(g, e) < CrossableAngledBeamsPlugin.SamePlace)
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found) return false;
                }
                return true;
            }
        }
    }
}