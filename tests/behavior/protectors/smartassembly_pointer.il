// Cleaned with -p sa. The variables that replace the localloc memory need a type.
.assembly extern mscorlib { .publickeytoken = (B7 7A 5C 56 19 34 E0 89) .ver 4:0:0:0 }
.assembly smartassembly_pointer { }
.module smartassembly_pointer.exe

.class private auto ansi abstract sealed Program extends [mscorlib]System.Object
{
	.method private static native int NativeInt() cil managed
	{
		.maxstack 2
		.locals init (void* V_0)
		ldc.i4.s 16
		localloc
		conv.u
		stloc.0
		ldloc.0
		ldc.i4.s 9
		conv.i
		stind.i
		ldloc.0
		ldind.i
		ret
	}

	.method private static void Main() cil managed
	{
		.entrypoint
		.maxstack 1
		call native int Program::NativeInt()
		conv.i4
		call void [mscorlib]System.Console::WriteLine(int32)
		ret
	}
}
