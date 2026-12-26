// Cleaned with -p sa. Only SmartAssembly's handlers may be removed, not the developer's.
// C# 5: it's compiled by the csc.exe that's included in .NET Framework
using System;
using System.IO;

// Made to look like SmartAssembly's error reporting, the signatures are the ones de4dot has always looked for
class CapturedException : Exception {
	public object[] Locals;
	public CapturedException(Exception inner, object[] locals) : base("captured", inner) { Locals = locals; }
}

// 3.x-4.x: returns the exception, the caller throws it
static class Reporter1 {
	public static Exception Core(Exception e, int offset, object[] locals) { return new CapturedException(e, locals); }
	public static Exception Helper(Exception e, int offset, object a, object b) { return Core(e, offset, new object[] { a, b }); }
}

// 5.x-6.x: returns nothing, the caller rethrows. The helper is in another type.
static class Reporter2 {
	public static void Core(Exception e, object[] locals) { e.Data["locals"] = locals.Length; }
}
static class Reporter2Helper {
	public static void Helper(Exception e, object a) { Reporter2.Core(e, new object[] { a }); }
}

// Throws the exception itself
static class Reporter3 {
	public static void Core(Exception e, object[] locals) { throw new CapturedException(e, locals); }
	public static void Helper(Exception e, object a) { Core(e, new object[] { a }); }
}

// Written by the developer
static class Log {
	public static void Write(Exception e, params object[] args) { Console.WriteLine("  log: " + e.Message + " " + args.Length); }
	public static void Write(Exception e) { Write(e, new object[0]); }
	public static void Write(Exception e, object a) { Write(e, new object[] { a }); }
	public static void Simple(Exception e) { Console.WriteLine("  simple log: " + e.Message); }
}

static class Program {
	static int Fail(int x) {
		if (x >= 0)
			throw new IOException("error " + x);
		return x;
	}

	static int Injected1(int x) { int y = x + 1; try { return Fail(y); } catch (Exception e) { throw Reporter1.Helper(e, 7, x, y); } }
	static int Injected2(int x) { int y = x + 1; try { return Fail(y); } catch (Exception e) { Reporter2Helper.Helper(e, y); throw; } }
	static int Injected3(int x) { int y = x + 1; try { return Fail(y); } catch (Exception e) { Reporter3.Helper(e, y); return 0; } }

	static bool Swallow1(int x) { try { Fail(x); return true; } catch (Exception e) { Log.Write(e); return false; } }
	static bool Swallow2(int x) { try { Fail(x); return true; } catch (Exception e) { Log.Write(e, x); return false; } }
	static bool Swallow3(int x) { try { Fail(x); return true; } catch (Exception e) { Log.Simple(e); return false; } }
	static int Rethrow1(int x) { try { return Fail(x); } catch (Exception e) { Log.Simple(e); throw; } }
	static int Rethrow2(int x) { try { return Fail(x); } catch (Exception e) { Log.Write(e, "message"); throw; } }

	static void Run(string name, Func<object> func) {
		string result;
		try { result = func().ToString(); }
		catch (Exception e) { result = "threw " + e.GetBaseException().Message; }
		Console.WriteLine(name + ": " + result);
	}

	static void Tests() {
		Run("Injected1", delegate { return Injected1(1); });
		Run("Injected2", delegate { return Injected2(1); });
		Run("Injected3", delegate { return Injected3(1); });
		Run("Swallow1", delegate { return Swallow1(1); });
		Run("Swallow2", delegate { return Swallow2(1); });
		Run("Swallow3", delegate { return Swallow3(1); });
		Run("Rethrow1", delegate { return Rethrow1(1); });
		Run("Rethrow2", delegate { return Rethrow2(1); });
	}

	static void Main() {
		try { Tests(); }
		catch (Exception e) { Log.Simple(e); }
	}
}
