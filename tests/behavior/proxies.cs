// Run before and after it's been cleaned by de4dot, the output must be the same.
// C# 5: it's compiled by the csc.exe that's included in .NET Framework
using System;
using System.Collections.Generic;

static class Program {
	// A proxy, but it's the entry point
	static void Main() { Tests.Run(); }
}

static class Tests {
	public static void Run() {
		Console.WriteLine("static constructor: " + OnlyCctor.Value);
		var list = Proxies.NewList(5);
		list.Add(1);
		Console.WriteLine("newobj: " + list.Count + " " + list.Capacity);
		Console.WriteLine("callvirt: " + Proxies.GetName(new Derived()));
		Console.WriteLine("generic: " + Proxies.TypeName<int>() + " " + Proxies.TypeName<string>());
		try {
			Proxies.Throw("x");
			Console.WriteLine("throw: not thrown");
		}
		catch (Exception ex) {
			Console.WriteLine("throw: " + ex.Message);
		}
		Console.WriteLine("reflection: " + (typeof(Proxies).GetMethod("Unused") != null));
		Console.WriteLine("truncate: " + Proxies.Truncate(300));
		Console.WriteLine("chain: " + Proxies.Chain1("a", "b"));
		Console.WriteLine("generic type: " + Box<int>.Describe(7) + " " + Box<string>.Describe("q"));
		Console.WriteLine("generic type's members: " + Box<int>.NewList(new int[] { 1, 2, 3 }).Count + " " + Box<string>.Join(new string[] { "a", "b" }));
		Console.WriteLine("this by ref: " + Proxies.Twice(new Struct { Value = 9 }));
		Console.WriteLine("six args: " + Proxies.Six1(1, 2, 3, 4, 5, 6));
		Console.WriteLine("property: " + Proxies.Property);
		Console.WriteLine("before the static constructor");
		SideEffect.Call();
		Func<string, string, string> func = Proxies.Chain1;
		Console.WriteLine("delegate: " + func("c", "d"));
	}
}

class Base { public virtual string Name() { return "Base"; } }
class Derived : Base { public override string Name() { return "Derived"; } }

struct Struct {
	public int Value;
	public int Twice() { Value++; return Value * 2; }
}

static class OnlyCctor {
	public static int Value;
	static OnlyCctor() { Initializer.Initialize(); }
}
static class Initializer {
	public static void Initialize() { OnlyCctor.Value = 41; OnlyCctor.Value++; }
}

static class SideEffect {
	static SideEffect() { Console.WriteLine("static constructor called"); }
	public static void Call() { Helpers.Print(); }
}

static class Box<T> {
	public static string Describe(T value) { return Helpers.Describe(value); }
	// The signatures of the called methods use the T of List<T>, not the T of Box<T>
	public static List<T> NewList(IEnumerable<T> values) { return new List<T>(values); }
	static void Add(List<T> list, T value) { list.Add(value); }
	public static string Join(T[] values) {
		var list = NewList(values);
		Add(list, values[0]);
		Other<T>.Add(list, values[1]);
		return string.Join(",", list);
	}
}

static class Other<U> {
	public static void Add(List<U> list, U value) { list.Add(value); }
}

static class Helpers {
	public static void Print() { var s = "print"; Console.WriteLine(s + "ed"); }
	public static string Describe<T>(T value) { var name = typeof(T).Name; return name + ":" + value; }
	public static string TypeName<T>() { var name = typeof(T).Name; return name + "!"; }
	public static Exception CreateException(string s) { var msg = s + "!"; return new Exception(msg); }
	public static int Increment(int i) { i++; return i; }
	public static int Six(int a, int b, int c, int d, int e, int f) { int r = a * 10 + b; r = r * 10 + c; r = r * 10 + d; r = r * 10 + e; return r * 10 + f; }
	public static string GetProperty() { var s = "prop"; return s + "erty"; }
	public static int Twice(ref Struct s) { return s.Twice(); }
}

public static class Proxies {
	internal static List<int> NewList(int capacity) { return new List<int>(capacity); }
	internal static string GetName(Base obj) { return obj.Name(); }
	internal static string TypeName<T>() { return Helpers.TypeName<T>(); }
	internal static void Throw(string s) { throw Helpers.CreateException(s); }
	public static void Unused(string s) { Console.WriteLine(s); }
	internal static int Truncate(int i) { return Truncate2((byte)i); }
	static int Truncate2(byte b) { return Helpers.Increment(b); }
	internal static string Chain1(string a, string b) { return Chain2(a, b); }
	static string Chain2(string a, string b) { return string.Concat(a, b); }
	internal static int Twice(Struct s) { return Helpers.Twice(ref s); }
	internal static int Six1(int a, int b, int c, int d, int e, int f) { return Helpers.Six(a, b, c, d, e, f); }
	public static string Property { get { return Helpers.GetProperty(); } }
}
