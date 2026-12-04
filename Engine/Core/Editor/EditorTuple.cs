// UnityEditor.Tuple<…>: the editor's internal tuples (Scriptable Build Pipeline's BuildLog keeps its metadata in them), as System.Tuple.
namespace UnityEditor
{
    internal static class Tuple
    {
        public static Tuple<T1> Create<T1>(T1 item1) => new Tuple<T1>(item1);
        public static Tuple<T1, T2> Create<T1, T2>(T1 item1, T2 item2) => new Tuple<T1, T2>(item1, item2);
        public static Tuple<T1, T2, T3> Create<T1, T2, T3>(T1 item1, T2 item2, T3 item3) => new Tuple<T1, T2, T3>(item1, item2, item3);
        public static Tuple<T1, T2, T3, T4> Create<T1, T2, T3, T4>(T1 item1, T2 item2, T3 item3, T4 item4) => new Tuple<T1, T2, T3, T4>(item1, item2, item3, item4);
        public static Tuple<T1, T2, T3, T4, T5> Create<T1, T2, T3, T4, T5>(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5) => new Tuple<T1, T2, T3, T4, T5>(item1, item2, item3, item4, item5);
        public static Tuple<T1, T2, T3, T4, T5, T6> Create<T1, T2, T3, T4, T5, T6>(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6) => new Tuple<T1, T2, T3, T4, T5, T6>(item1, item2, item3, item4, item5, item6);
        public static Tuple<T1, T2, T3, T4, T5, T6, T7> Create<T1, T2, T3, T4, T5, T6, T7>(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6, T7 item7) => new Tuple<T1, T2, T3, T4, T5, T6, T7>(item1, item2, item3, item4, item5, item6, item7);
        public static Tuple<T1, T2, T3, T4, T5, T6, T7, Tuple<T8>> Create<T1, T2, T3, T4, T5, T6, T7, T8>(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6, T7 item7, T8 item8) => new Tuple<T1, T2, T3, T4, T5, T6, T7, Tuple<T8>>(item1, item2, item3, item4, item5, item6, item7, new Tuple<T8>(item8));
    }

    [System.Serializable] internal class Tuple<T1> : System.Tuple<T1> { public Tuple(T1 item1) : base(item1) { } }
    [System.Serializable] internal class Tuple<T1, T2> : System.Tuple<T1, T2> { public Tuple(T1 item1, T2 item2) : base(item1, item2) { } }
    [System.Serializable] internal class Tuple<T1, T2, T3> : System.Tuple<T1, T2, T3> { public Tuple(T1 item1, T2 item2, T3 item3) : base(item1, item2, item3) { } }
    [System.Serializable] internal class Tuple<T1, T2, T3, T4> : System.Tuple<T1, T2, T3, T4> { public Tuple(T1 item1, T2 item2, T3 item3, T4 item4) : base(item1, item2, item3, item4) { } }
    [System.Serializable] internal class Tuple<T1, T2, T3, T4, T5> : System.Tuple<T1, T2, T3, T4, T5> { public Tuple(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5) : base(item1, item2, item3, item4, item5) { } }
    [System.Serializable] internal class Tuple<T1, T2, T3, T4, T5, T6> : System.Tuple<T1, T2, T3, T4, T5, T6> { public Tuple(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6) : base(item1, item2, item3, item4, item5, item6) { } }
    [System.Serializable] internal class Tuple<T1, T2, T3, T4, T5, T6, T7> : System.Tuple<T1, T2, T3, T4, T5, T6, T7> { public Tuple(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6, T7 item7) : base(item1, item2, item3, item4, item5, item6, item7) { } }
    [System.Serializable] internal class Tuple<T1, T2, T3, T4, T5, T6, T7, TRest> : System.Tuple<T1, T2, T3, T4, T5, T6, T7, TRest> { public Tuple(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6, T7 item7, TRest rest) : base(item1, item2, item3, item4, item5, item6, item7, rest) { } }
}
