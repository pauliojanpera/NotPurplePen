using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace PurplePen
{
    // The turn of a drawing that uses all the processors, so that one such drawing draws at a time. The drawings that wait
    // go by their order, the lowest first, and a drawing that has the turn gives way to those that go before it.
    internal sealed class DrawingTurn : IDisposable
    {
        // The orders of the drawings that wait, and whether a drawing has the turn. The list is the lock of both.
        private static readonly List<float> waitingOrders = new List<float>();
        private static bool isTaken;

        private readonly float order;
        private readonly Action throwOnCancel;
        private bool isHeld;

        // Wait for the turn of a drawing.
        // order: the order of the drawing.
        // throwOnCancel: called now and then while the drawing waits, to throw if it is to stop, or null.
        public DrawingTurn(float order, Action throwOnCancel)
        {
            this.order = order;
            this.throwOnCancel = throwOnCancel;
            lock (waitingOrders)
                waitingOrders.Add(order);
            Take();
        }

        // Let the drawings that wait and go before this one draw first. This one waits from the moment when it gives the turn, so
        // no drawing that comes after it goes first. The drawing calls it where it holds no lock that they need.
        public void GiveWay()
        {
            lock (waitingOrders) {
                if (!waitingOrders.Any(waitingOrder => waitingOrder < order))
                    return;
                waitingOrders.Add(order);
                Release();
            }
            Take();
        }

        // End the turn.
        public void Dispose()
        {
            lock (waitingOrders) {
                if (isHeld)
                    Release();
            }
        }

        // Wait until no drawing has the turn and none of those that wait goes before this one, and take the turn. The order of the
        // drawing is among those that wait.
        private void Take()
        {
            try {
                while (!isHeld) {
                    throwOnCancel?.Invoke();
                    lock (waitingOrders) {
                        // Drawings that start at the same time come here in any order, so the first of them waits for the others.
                        Monitor.Wait(waitingOrders, 20);
                        isHeld = !isTaken && waitingOrders.Min() == order;
                        isTaken |= isHeld;
                    }
                }
            }
            finally {
                lock (waitingOrders)
                    waitingOrders.Remove(order);
            }
        }

        // Give the turn to the drawings that wait. The caller has the lock and the turn.
        private void Release()
        {
            isHeld = isTaken = false;
            Monitor.PulseAll(waitingOrders);
        }
    }
}
