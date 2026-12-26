// Cleaned with -p ds. A type check isn't a cast.
using System;

static class Program {
	static object Get(int n) {
		if (n == 0)
			return 42;
		return "text";
	}

	static bool Is(int n) { object o = Get(n); Console.Write(""); return o is string; }
	static bool As(int n) { object o = Get(n); Console.Write(""); return o as string == null; }
	static int KnownType(string s) { object o = s; Console.Write(""); return ((string)o).Length; }

	static void Main() {
		Console.WriteLine("is: " + Is(0) + " " + Is(1));
		Console.WriteLine("as: " + As(0) + " " + As(1));
		Console.WriteLine("cast: " + KnownType("abc"));
	}
}
