using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace WTTG2MP.Game.Modes.Operator
{
    /// <summary>
    /// The solo test: the hacker's controls, clicks, crosshair and cursor as they were before the director's console locked them,
    /// put back when the player switches back to the hacker (a guest's console never gives its world back, so it saves nothing).
    /// </summary>
    internal sealed class PlayerLocks
    {
        static readonly AccessTools.FieldRef<baseController, bool> Master = AccessTools.FieldRefAccess<baseController, bool>("masterLock");
        static readonly AccessTools.FieldRef<baseController, bool> Control = AccessTools.FieldRefAccess<baseController, bool>("lockControl");
        static readonly AccessTools.FieldRef<baseController, bool> Mouse = AccessTools.FieldRefAccess<baseController, bool>("lockMouse");
        static readonly AccessTools.FieldRef<baseController, bool> Over = AccessTools.FieldRefAccess<baseController, bool>("overWriteLocks");
        static readonly AccessTools.FieldRef<InteractionManager, bool> ImMaster = AccessTools.FieldRefAccess<InteractionManager, bool>("masterLock");
        static readonly AccessTools.FieldRef<InteractionManager, bool> ImLock = AccessTools.FieldRefAccess<InteractionManager, bool>("lockInteraction");
        static readonly AccessTools.FieldRef<crossHairBehaviour, bool> CrossHidden = AccessTools.FieldRefAccess<crossHairBehaviour, bool>("hideCrossHairGroup");

        struct Ctl
        {
            public baseController C;
            public bool Master, Control, Mouse, Over;
            public GAME_CONTROLLER_STATE State;
        }

        readonly List<Ctl> controllers = new List<Ctl>();
        InteractionManager im;
        bool imMaster, imLock;
        crossHairBehaviour cross;
        bool crossHidden, crossCanvas;
        bool cursorVisible;
        CursorLockMode cursorLock;

        public static PlayerLocks Save()
        {
            var s = new PlayerLocks();
            foreach (baseController c in Object.FindObjectsOfType<baseController>())
                s.controllers.Add(new Ctl { C = c, Master = Master(c), Control = Control(c), Mouse = Mouse(c), Over = Over(c), State = c.MyState });
            s.im = GameManager.InteractionManager;
            if (s.im != null)
            {
                s.imMaster = ImMaster(s.im);
                s.imLock = ImLock(s.im);
            }
            s.cross = GameManager.BehaviourManager != null ? GameManager.BehaviourManager.CrossHairBehaviour : null;
            if (s.cross != null)
            {
                s.crossHidden = CrossHidden(s.cross);
                s.crossCanvas = s.cross.CrossHairCanvas != null && s.cross.CrossHairCanvas.enabled;
            }
            s.cursorVisible = Cursor.visible;
            s.cursorLock = Cursor.lockState;
            return s;
        }

        public void Restore()
        {
            foreach (Ctl c in controllers)
            {
                if (c.C == null) continue;
                Master(c.C) = c.Master;
                Control(c.C) = c.Control;
                Mouse(c.C) = c.Mouse;
                Over(c.C) = c.Over;
                c.C.MyState = c.State;
            }
            if (im != null)
            {
                ImMaster(im) = imMaster;
                ImLock(im) = imLock;
            }
            if (cross != null)
            {
                CrossHidden(cross) = crossHidden;
                if (cross.CrossHairCanvas != null) cross.CrossHairCanvas.enabled = crossCanvas;
            }
            Cursor.visible = cursorVisible;
            Cursor.lockState = cursorLock;
        }
    }
}
