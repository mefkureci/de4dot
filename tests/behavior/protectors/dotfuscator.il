// Cleaned with -p df
.assembly extern mscorlib { .publickeytoken = (B7 7A 5C 56 19 34 E0 89) .ver 4:0:0:0 }
.assembly dotfuscator { }
.module dotfuscator.exe

.class private auto ansi abstract sealed Program extends [mscorlib]System.Object
{
	// It always returns the same value, but it also does something else
	.method assembly static int32 SideEffect(int32 x) cil managed
	{
		.maxstack 1
		ldstr "  side effect"
		call void [mscorlib]System.Console::WriteLine(string)
		ldc.i4.5
		ret
	}

	// Nothing else, it can be inlined
	.method assembly static int32 Constant(int32 x) cil managed
	{
		.maxstack 2
		ldarg.0
		ldc.i4.3
		xor
		ret
	}

	// Reads another variable, not the one that was just written
	.method assembly static int32 OtherVariable(int32& r) cil managed
	{
		.maxstack 2
		.locals init (int32& V_0, int32 V_1)
		ldarg.0
		stloc.0
		ldc.i4.7
		stloc.1
		ldloc.0
		ldind.i4
		ldloc.1
		add
		ret
	}

	// ldind is the instruction before the last one
	.method assembly static int32 AtTheEnd() cil managed
	{
		.maxstack 1
		.locals init (int32 V_0)
		ldc.i4.7
		stloc.0
		ldloca.s V_0
		ldind.i4
		ret
	}

	.method private static void Main() cil managed
	{
		.entrypoint
		.maxstack 2
		.locals init (int32 V_0)
		ldc.i4.1
		call int32 Program::SideEffect(int32)
		call void [mscorlib]System.Console::WriteLine(int32)
		ldc.i4.1
		call int32 Program::Constant(int32)
		call void [mscorlib]System.Console::WriteLine(int32)
		ldc.i4.s 20
		stloc.0
		ldloca.s V_0
		call int32 Program::OtherVariable(int32&)
		call void [mscorlib]System.Console::WriteLine(int32)
		call int32 Program::AtTheEnd()
		call void [mscorlib]System.Console::WriteLine(int32)
		ret
	}
}
