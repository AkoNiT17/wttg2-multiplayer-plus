using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace WTTG2MP.Game.Patches
{
    /// <summary>
    /// Fix for a bug of the game itself, in every mode, single player included: walking looks like 50 fps at any frame rate.
    /// moveableController moves the player and the camera's head bob in FixedUpdate (a 0.02 s step), while the mouse look
    /// turns every frame. The camera is drawn between the last two steps instead (at most one step, 20 ms, behind).
    ///
    /// Only the drawn picture changes: the camera is shifted in LateUpdate and put back at the end of the frame, so the
    /// movement, the collisions, the interaction ray and the saves see the game's own positions.
    /// </summary>
    internal static class SmoothWalk
    {
        static readonly AccessTools.FieldRef<baseController, Camera> CameraOf = AccessTools.FieldRefAccess<baseController, Camera>("MyCamera");
        static readonly AccessTools.FieldRef<baseController, bool> LockControl = AccessTools.FieldRefAccess<baseController, bool>("lockControl");

        // the last step: the controller and its camera, before and after
        static Transform body, cam;
        static Vector3 bodyFrom, bodyTo, camFrom, camTo;

        // the shift of this frame
        static Transform shiftedParent;
        static Vector3 original, shifted;
        static bool isShifted;

        // moveableController.FixedUpdate() (private)
        public static void StepPrefix(moveableController __instance)
        {
            Restore();
            if (LockControl(__instance))
            {
                if (body == __instance.transform) body = null; // no step: something else moves the player, or nothing does
                return;
            }
            Camera c = CameraOf(__instance);
            body = c != null ? __instance.transform : null;
            if (body == null) return;
            cam = c.transform;
            bodyFrom = bodyTo = body.position;
            camFrom = camTo = cam.localPosition;
        }

        public static void StepPostfix(moveableController __instance)
        {
            if (body == null || cam == null || body != __instance.transform) return;
            bodyTo = body.position;
            camTo = cam.localPosition;
        }

        /// <summary>LateUpdate, after everything that places the main camera.</summary>
        public static void Apply()
        {
            Restore();
            if (body == null || cam == null || !cam.IsChildOf(body)) return;
            // moved since the step (a teleport, a tween, a cutscene): that position is the one to draw
            if (body.position != bodyTo || cam.localPosition != camTo) return;
            float back = 1f - Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            Vector3 offset = (bodyFrom - bodyTo) * back;
            if (cam.parent != null) offset += cam.parent.TransformVector((camFrom - camTo) * back);
            if (offset == Vector3.zero) return;
            original = cam.localPosition;
            cam.position += offset;
            shifted = cam.localPosition;
            shiftedParent = cam.parent;
            isShifted = true;
        }

        static void Restore()
        {
            if (!isShifted) return;
            isShifted = false;
            if (cam != null && cam.parent == shiftedParent && cam.localPosition == shifted) cam.localPosition = original;
        }

        /// <summary>Puts the camera back once the frame is drawn (a coroutine of the plugin, for the whole process).</summary>
        public static IEnumerator RestoreAfterFrames()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                Restore();
            }
        }
    }
}
