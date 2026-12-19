using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trapped.Gameplay
{
    public class PhotoInventory : MonoBehaviour
    {
        readonly List<PhotoPrintData> discovered = new List<PhotoPrintData>();
        readonly List<PhotoPrintData> cycleBuffer = new List<PhotoPrintData>();
        PhotoPrintData activePrint;

        public IReadOnlyList<PhotoPrintData> Discovered => discovered;
        public PhotoPrintData ActivePrint => activePrint;

        public void Acquire(PhotoPrintData print, bool equip)
        {
            if (print == null) return;
            if (!HasDiscovered(print.printId))
                discovered.Add(print);
            if (equip)
                activePrint = print;
        }

        public bool HasDiscovered(string printId)
        {
            for (int i = 0; i < discovered.Count; i++)
            {
                if (string.Equals(discovered[i].printId, printId, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public bool CycleNextUnsolved(Func<string, bool> isPrintSolvedCheck)
        {
            cycleBuffer.Clear();
            for (int i = 0; i < discovered.Count; i++)
            {
                PhotoPrintData p = discovered[i];
                if (p != null && (isPrintSolvedCheck == null || !isPrintSolvedCheck(p.printId)))
                    cycleBuffer.Add(p);
            }
            if (cycleBuffer.Count == 0)
            {
                activePrint = null;
                return false;
            }
            int idx = cycleBuffer.IndexOf(activePrint);
            int nextIdx = idx < 0 ? 0 : (idx + 1) % cycleBuffer.Count;
            activePrint = cycleBuffer[nextIdx];
            return true;
        }

        public void ClearActive()
        {
            activePrint = null;
        }

        public void ResetAll()
        {
            discovered.Clear();
            activePrint = null;
        }
    }
}
