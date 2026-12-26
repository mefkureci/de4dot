// Cleaned with -p an. Only the StackFrameHelper handlers may be removed, not the developer's.
// C# 5: it's compiled by the csc.exe that's included in .NET Framework
using System;
using System.IO;

// It has the signature that de4dot looks for. Agile.NET's own class looks the same.
static class Helper {
	public static void Report(Exception e, object[] args) { Console.WriteLine("  report: " + e.Message + " " + args.Length); }
}

static class Program {
	static int Fail(int x) {
		if (x >= 0)
			throw new IOException("error " + x);
		return x;
	}

	static bool Swallow(int x) { try { Fail(x); return true; } catch (Exception e) { Helper.Report(e, new object[] { x }); return false; } }

	static void Main() {
		Console.WriteLine(Swallow(1));
	}
}
