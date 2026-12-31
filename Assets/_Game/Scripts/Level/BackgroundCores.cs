using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Stealth.Level
{
    /// <summary>
    /// Where the long sums that use every core run (a house's bounced light): threads of their own below the usual priority,
    /// one core left free. On the shared pool's threads they took every core from the frame, the sound, the voice and Steam
    /// for as long as they lasted; here whatever has to be on time goes first, and they take what is left. A loop inside
    /// such a loop runs here too. The threads end when there has been nothing to do for a while.
    /// </summary>
    public sealed class BackgroundCores : TaskScheduler
    {
        const int IdleMs = 2000;

        static readonly BackgroundCores s_One = new(Math.Max(1, Environment.ProcessorCount - 1));

        /// <summary>What a Parallel loop of such work is given.</summary>
        public static ParallelOptions Options => new() { TaskScheduler = s_One };

        [ThreadStatic] static BackgroundCores s_Mine; // survives Play: set once by each of its own threads, which know whose they are

        readonly int m_Most;
        readonly Queue<Task> m_Tasks = new();
        int m_Threads, m_Idle;

        internal BackgroundCores(int most) => m_Most = most;

        public override int MaximumConcurrencyLevel => m_Most;

        protected override void QueueTask(Task task)
        {
            lock (m_Tasks)
            {
                m_Tasks.Enqueue(task);
                if (m_Idle >= m_Tasks.Count) { Monitor.Pulse(m_Tasks); return; }
                if (m_Threads >= m_Most) return;
                m_Threads++;
            }
            new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Background sums" }.Start();
        }

        void Work()
        {
            s_Mine = this;
            while (true)
            {
                Task task;
                lock (m_Tasks)
                {
                    while (m_Tasks.Count == 0)
                    {
                        m_Idle++;
                        bool woken = Monitor.Wait(m_Tasks, IdleMs);
                        m_Idle--;
                        if (woken || m_Tasks.Count > 0) continue;
                        m_Threads--;
                        return;
                    }
                    task = m_Tasks.Dequeue();
                }
                TryExecuteTask(task);
            }
        }

        // (a loop inside a loop: the thread that waits for its own pieces does them itself, or all could wait for each other)
        protected override bool TryExecuteTaskInline(Task task, bool queued) => s_Mine == this && TryExecuteTask(task);

        protected override IEnumerable<Task> GetScheduledTasks()
        {
            lock (m_Tasks) return m_Tasks.ToArray();
        }
    }
}
