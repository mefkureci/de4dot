// Cleaned with -p an. One handler is removed and the other one is kept, so the class that's called must be kept too.
// C# 5: it's compiled by the csc.exe that's included in .NET Framework
using System;
using System.IO;

static class StackFrameHelper {
	public static void Report(Exception e, object[] args) { e.Data["args"] = args.Length; }
}

static class Program {
	static int Fail(int x) {
		if (x >= 0)
			throw new IOException("error " + x);
		return x;
	}

	static int Injected(int x) { try { return Fail(x); } catch (Exception e) { StackFrameHelper.Report(e, new object[] { x }); throw; } }
	static bool Swallow(int x) { try { Fail(x); return true; } catch (Exception e) { StackFrameHelper.Report(e, new object[] { x }); return false; } }

	static void Main() {
		try { Injected(1); }
		catch (IOException e) { Console.WriteLine("caught " + e.Message); }
		Console.WriteLine(Swallow(2));
	}
}
