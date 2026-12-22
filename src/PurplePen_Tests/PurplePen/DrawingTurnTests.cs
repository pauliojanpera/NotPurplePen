#if TEST

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PurplePen.Tests
{
    // The turns of the drawings that use all the processors (DrawingTurn).
    [TestClass]
    public class DrawingTurnTests: TestFixtureBase
    {
        // The drawings that wait go one at a time by their order. A drawing that is cancelled as it waits throws, and the
        // others go on.
        [TestMethod]
        public void WaitingDrawingsGoByTheirOrder()
        {
            ConcurrentQueue<float> turns = new ConcurrentQueue<float>();
            int drawing = 0;
            Task[] waiting;
            using (DrawingTurn first = new DrawingTurn(10, null)) {
                waiting = StartToWait(new[] { 3F, float.MaxValue, 1F, 20F, 2F }, turn => {
                    Assert.AreEqual(1, Interlocked.Increment(ref drawing), "drawings at a time");
                    turns.Enqueue(turn);
                    Thread.Sleep(5);
                    Interlocked.Decrement(ref drawing);
                }, cancelledOrder: 2F);
                Assert.IsTrue(turns.IsEmpty, "the first drawing has the turn");
            }
            Task.WaitAll(waiting.Where((task, index) => index != 4).ToArray());
            CollectionAssert.AreEqual(new[] { 1F, 3F, 20F, float.MaxValue }, turns.ToArray());
            Assert.IsInstanceOfType(Assert.ThrowsExactly<AggregateException>(() => waiting[4].Wait()).InnerException, typeof(OperationCanceledException));
        }

        // A drawing that gives way lets the drawings that go before it draw, and has the turn again before those that come
        // after it.
        [TestMethod]
        public void DrawingGivesWayToThoseThatGoBeforeIt()
        {
            ConcurrentQueue<float> turns = new ConcurrentQueue<float>();
            Task[] waiting;
            using (DrawingTurn first = new DrawingTurn(10, null)) {
                waiting = StartToWait(new[] { 20F, 5F, 7F }, turns.Enqueue);
                first.GiveWay();
                CollectionAssert.AreEqual(new[] { 5F, 7F }, turns.ToArray());
                first.GiveWay();
                Thread.Sleep(100);
                CollectionAssert.AreEqual(new[] { 5F, 7F }, turns.ToArray());
            }
            Task.WaitAll(waiting);
            CollectionAssert.AreEqual(new[] { 5F, 7F, 20F }, turns.ToArray());
        }

        // Start drawings that wait for their turn, each on a thread of its own. Returns when each of them waits.
        // orders: the orders of the drawings.
        // draw: called with the order of a drawing that has the turn.
        // cancelledOrder: the order of a drawing that is cancelled as it waits, or 0 for none.
        private static Task[] StartToWait(float[] orders, Action<float> draw, float cancelledOrder = 0)
        {
            using (CountdownEvent allWait = new CountdownEvent(orders.Length)) {
                Task[] tasks = orders.Select(order => Task.Factory.StartNew(() => {
                    int checks = 0;
                    using (DrawingTurn turn = new DrawingTurn(order, () => {
                        if (++checks != 2)
                            return;
                        allWait.Signal();
                        if (order == cancelledOrder)
                            throw new OperationCanceledException();
                    }))
                        draw(order);
                }, TaskCreationOptions.LongRunning)).ToArray();
                Assert.IsTrue(allWait.Wait(30000), "the drawings wait");
                return tasks;
            }
        }
    }
}

#endif
