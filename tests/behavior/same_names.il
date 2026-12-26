// Two proxies with the same name and signature (allowed since they're privatescope), and one that
// uses the long form of ldarg
.assembly extern mscorlib
{
  .publickeytoken = (B7 7A 5C 56 19 34 E0 89 )
  .ver 4:0:0:0
}
.assembly same_names
{
}
.module same_names.exe

.class private auto ansi abstract sealed beforefieldinit C
    extends [mscorlib]System.Object
{
    .method private static int32 first(int32 a) cil managed noinlining
    {
        ldarg.0
        ldc.i4.1
        add
        starg.s a
        ldarg.0
        ret
    }
    .method private static int32 second(int32 a) cil managed noinlining
    {
        ldarg.0
        ldc.i4.2
        add
        starg.s a
        ldarg.0
        ret
    }
    .method private static int32 sum(int32 a, int32 b, int32 c, int32 d, int32 e) cil managed noinlining
    {
        ldarg.0
        ldarg.1
        add
        ldarg.2
        add
        ldarg.3
        add
        ldarg.s e
        mul
        starg.s a
        ldarg.0
        ret
    }
    .method privatescope static int32 z$PST06000004(int32 a) cil managed
    {
        ldarg.0
        call      int32 C::first(int32)
        ret
    }
    .method privatescope static int32 z$PST06000005(int32 a) cil managed
    {
        ldarg.0
        call      int32 C::second(int32)
        ret
    }
    .method private static int32 longForm(int32 a, int32 b, int32 c, int32 d, int32 e) cil managed
    {
        ldarg     a
        ldarg     b
        ldarg     c
        ldarg     d
        ldarg     e
        call      int32 C::sum(int32, int32, int32, int32, int32)
        ret
    }
    .method public static void Main() cil managed
    {
        .entrypoint
        ldc.i4.s  10
        call      int32 C::z$PST06000004(int32)
        call      void [mscorlib]System.Console::WriteLine(int32)
        ldc.i4.s  10
        call      int32 C::z$PST06000005(int32)
        call      void [mscorlib]System.Console::WriteLine(int32)
        ldc.i4.1
        ldc.i4.2
        ldc.i4.3
        ldc.i4.4
        ldc.i4.5
        call      int32 C::longForm(int32, int32, int32, int32, int32)
        call      void [mscorlib]System.Console::WriteLine(int32)
        ret
    }
}
