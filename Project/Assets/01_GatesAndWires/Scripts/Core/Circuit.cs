// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace LogicSim.GatesAndWires
{
    public enum GateKind { Nand, And, Or, Nor, Xor, Xnor, Not, Buffer }

    /// <summary>
    ///     Event-driven gate-level simulation. Wires are nets holding one bit; gates read nets and drive one net
    ///     after a delay in ticks. Nothing is evaluated unless one of its inputs changed: setting a net queues an
    ///     event, each tick applies the events due, and only the gates fed by nets that really changed are
    ///     evaluated, scheduling their own output events. A delay of at least one tick makes feedback loops
    ///     (latches, oscillators) well defined.
    ///     Delays are inertial, as in real gates: if a gate changes its mind before its output has changed, the
    ///     pending change is cancelled, so a pulse shorter than a gate's delay never gets through it. With one-tick
    ///     delays nothing can change in between, so this only matters for slower gates
    /// </summary>
    public sealed class Circuit
    {
        struct GateData
        {
            public GateKind Kind;
            public int[] Inputs;
            public int Output, Delay;
        }

        struct Event : IComparable<Event>
        {
            public long Time, Order;
            public int Net, Generation;
            public bool Value;

            public int CompareTo(Event other) => Time != other.Time ? Time.CompareTo(other.Time) : Order.CompareTo(other.Order);
        }

        readonly List<bool> values = new List<bool>();
        // The value a net will have once the events already queued for it have happened
        readonly List<bool> projected = new List<bool>();
        readonly List<List<int>> fanout = new List<List<int>>();
        readonly List<int> changes = new List<int>();
        // Bumped whenever a net's pending change is replaced: queued events of an older generation are stale
        readonly List<int> generation = new List<int>();
        readonly List<GateData> gates = new List<GateData>();
        readonly MinHeap<Event> queue = new MinHeap<Event>();
        readonly List<int> dirty = new List<int>();
        readonly List<int> dirtyMark = new List<int>();
        long order;
        int mark, live;

        public long Time { get; private set; }
        /// <summary> Gate evaluations so far: the work an event-driven simulator saves </summary>
        public long Evaluations { get; private set; }
        public long EventsApplied { get; private set; }
        public int NetCount => values.Count;
        public int GateCount => gates.Count;
        public int Pending => live;

        public bool this[int net] => values[net];

        /// <summary> How many times a net has changed value: a clock or an oscillator shows up here </summary>
        public int Changes(int net) => changes[net];

        /// <summary> Raised as each net changes, with the time, for traces and waveforms </summary>
        public event Action<int, bool, long> NetChanged;

        public int AddNet(bool value = false)
        {
            values.Add(value);
            projected.Add(value);
            fanout.Add(new List<int>());
            changes.Add(0);
            generation.Add(0);
            return values.Count - 1;
        }

        /// <summary> Inputs go as an array so they can never be mistaken for the delay </summary>
        public int AddGate(GateKind kind, int output, int[] inputs, int delay = 1)
        {
            if (delay < 1) throw new ArgumentOutOfRangeException(nameof(delay), "a gate needs at least one tick of delay");
            int index = gates.Count;
            gates.Add(new GateData { Kind = kind, Inputs = inputs, Output = output, Delay = delay });
            dirtyMark.Add(0);
            foreach (int i in inputs) fanout[i].Add(index);
            // A new gate may disagree with its output's current value: let it drive the net
            Schedule(index);
            return index;
        }

        /// <summary> Builds a gate and its output net in one go; returns the net </summary>
        public int Gate(GateKind kind, params int[] inputs)
        {
            int net = AddNet();
            AddGate(kind, net, inputs);
            return net;
        }

        public static bool Evaluate(GateKind kind, IReadOnlyList<int> inputs, Func<int, bool> read)
        {
            switch (kind)
            {
                case GateKind.Not: return !read(inputs[0]);
                case GateKind.Buffer: return read(inputs[0]);
            }
            bool all = true, any = false, odd = false;
            for (int i = 0; i < inputs.Count; i++)
            {
                bool v = read(inputs[i]);
                all &= v;
                any |= v;
                odd ^= v;
            }
            switch (kind)
            {
                case GateKind.Nand: return !all;
                case GateKind.And: return all;
                case GateKind.Or: return any;
                case GateKind.Nor: return !any;
                case GateKind.Xor: return odd;
                case GateKind.Xnor: return !odd;
            }
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        /// <summary> Drives a net from outside (a switch), taking effect now </summary>
        public void Set(int net, bool value) => Drive(net, value, 0);

        /// <summary> Makes <paramref name="value"/> the net's next value, replacing whatever change was pending </summary>
        void Drive(int net, bool value, int delay)
        {
            if (projected[net] == value) return;
            if (projected[net] != values[net]) live--; // the pending change is cancelled
            projected[net] = value;
            generation[net]++;
            if (value == values[net]) return; // back where it is now: a pulse shorter than the delay, swallowed
            live++;
            queue.Push(new Event { Time = Time + delay, Order = order++, Net = net, Value = value, Generation = generation[net] });
        }

        void Schedule(int gateIndex)
        {
            var g = gates[gateIndex];
            Evaluations++;
            Drive(g.Output, Evaluate(g.Kind, g.Inputs, n => values[n]), g.Delay);
        }

        /// <summary> Applies every event due now, evaluates the gates they reach, and moves time on one tick </summary>
        public void Tick()
        {
            mark++;
            dirty.Clear();
            while (queue.Count > 0 && queue.Peek().Time <= Time)
            {
                var e = queue.Pop();
                if (e.Generation != generation[e.Net]) continue;
                live--;
                if (values[e.Net] == e.Value) continue;
                values[e.Net] = e.Value;
                changes[e.Net]++;
                EventsApplied++;
                NetChanged?.Invoke(e.Net, e.Value, Time);
                foreach (int g in fanout[e.Net])
                    if (dirtyMark[g] != mark)
                    {
                        dirtyMark[g] = mark;
                        dirty.Add(g);
                    }
            }
            foreach (int g in dirty) Schedule(g);
            Time++;
        }

        /// <summary> Ticks until nothing is queued, or <paramref name="limit"/> ticks have passed (an oscillator never settles) </summary>
        /// <returns> The ticks it took, or -1 if it did not settle </returns>
        public int Settle(int limit = 100000)
        {
            for (int t = 0; t < limit; t++)
            {
                if (live == 0) return t;
                Tick();
            }
            return live == 0 ? limit : -1;
        }

        /// <summary> Unsigned value of a group of nets, least significant first </summary>
        public ulong Read(IReadOnlyList<int> nets)
        {
            ulong v = 0;
            for (int i = 0; i < nets.Count; i++)
                if (values[nets[i]])
                    v |= 1UL << i;
            return v;
        }

        public void Write(IReadOnlyList<int> nets, ulong value)
        {
            for (int i = 0; i < nets.Count; i++) Set(nets[i], ((value >> i) & 1) != 0);
        }

        /// <summary>
        ///     What a simulator without events would do: evaluate every gate every tick until nothing changes, with
        ///     the same delays. Used to measure how much work events save
        /// </summary>
        public static long FullEvaluationCost(int gates, int ticks) => (long)gates * ticks;
    }

    /// <summary> Binary heap: the smallest item comes out first </summary>
    public sealed class MinHeap<T> where T : IComparable<T>
    {
        readonly List<T> items = new List<T>();
        public int Count => items.Count;
        public T Peek() => items[0];

        public void Push(T item)
        {
            items.Add(item);
            int i = items.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (items[parent].CompareTo(items[i]) <= 0) break;
                (items[parent], items[i]) = (items[i], items[parent]);
                i = parent;
            }
        }

        public T Pop()
        {
            var top = items[0];
            int last = items.Count - 1;
            items[0] = items[last];
            items.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = i * 2 + 1, r = l + 1, s = i;
                if (l < items.Count && items[l].CompareTo(items[s]) < 0) s = l;
                if (r < items.Count && items[r].CompareTo(items[s]) < 0) s = r;
                if (s == i) break;
                (items[s], items[i]) = (items[i], items[s]);
                i = s;
            }
            return top;
        }
    }
}
