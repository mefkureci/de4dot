/*
    Copyright (C) 2011-2015 de4dot@gmail.com

    This file is part of de4dot.

    de4dot is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    de4dot is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with de4dot.  If not, see <http://www.gnu.org/licenses/>.
*/

using System.Collections.Generic;
using dnlib.DotNet;
using dnlib.DotNet.Emit;
using de4dot.blocks;
using de4dot.blocks.cflow;

namespace de4dot.code {
	/// <summary>
	/// Some obfuscators replace a call with a call to a static proxy method that only loads its arguments, calls
	/// the real method and returns. This class restores the original calls and removes the unused proxies.
	/// See docs/methodProxy.md.
	/// </summary>
	class ProxyMethodInliner {
		// Proxies can call other proxies, possibly in a loop
		const int MAX_PROXY_DEPTH = 20;

		readonly ModuleDef module;
		// The original call is saved since the proxy's body can be modified after it's been added
		readonly Dictionary<MethodDef, Instruction> proxies = new Dictionary<MethodDef, Instruction>();
		readonly HashSet<MethodDef> inlinedProxies = new HashSet<MethodDef>();
		AccessChecker accessChecker;

		/// <param name="module">The final module, i.e., after it's been decrypted and reloaded</param>
		/// <param name="ignoredTokens">Methods that must still be called by their callers, eg. string decrypters</param>
		public ProxyMethodInliner(ModuleDef module, HashSet<int> ignoredTokens) {
			this.module = module;
			foreach (var type in module.GetTypes()) {
				foreach (var method in type.Methods) {
					if (ignoredTokens.Contains(method.MDToken.ToInt32()))
						continue;
					var call = GetProxiedCall(method);
					if (call != null)
						proxies[method] = call;
				}
			}
		}

		Instruction GetProxiedCall(MethodDef method) {
			if (!method.IsStatic || method.IsStaticConstructor || method == module.EntryPoint)
				return null;
			if (method.HasGenericParameters || method.MethodSig == null)
				return null;

			CilBody body;
			try {
				body = method.Body;
			}
			catch {
				return null;	// Invalid method body, reported when it's deobfuscated
			}
			if (body == null || body.HasExceptionHandlers)
				return null;

			var instrs = body.Instructions;
			int numArgs = method.MethodSig.Params.Count;
			if (instrs.Count != numArgs + 2 || instrs[numArgs + 1].OpCode.Code != Code.Ret)
				return null;
			for (int i = 0; i < numArgs; i++) {
				if (!instrs[i].IsLdarg() || instrs[i].GetParameterIndex() != i)
					return null;
			}

			var call = instrs[numArgs];
			if (!(call.Operand is IMethod calledMethod) || calledMethod.MethodSig == null || calledMethod.DeclaringType == null)
				return null;
			if (calledMethod.ResolveMethodDef() == method)
				return null;
			switch (call.OpCode.Code) {
			case Code.Call:
			case Code.Callvirt:
				if (!HasSameSignature(method.MethodSig, calledMethod))
					return null;
				break;

			case Code.Newobj:
				if (!HasSameSignatureAsCtor(method.MethodSig, calledMethod))
					return null;
				break;

			default:
				return null;
			}
			return new Instruction(call.OpCode, call.Operand);
		}

		static bool HasSameSignature(MethodSig proxySig, IMethod calledMethod) {
			var sig = calledMethod.MethodSig;
			if (sig.IsVarArg || sig.ExplicitThis)
				return false;
			int thisCount = sig.HasThis ? 1 : 0;
			if (thisCount != 0 && (proxySig.Params.Count == 0 || !IsThisType(proxySig.Params[0], calledMethod.DeclaringType)))
				return false;
			return HasSameParams(proxySig, calledMethod, thisCount) &&
				IsSameStackType(proxySig.RetType, Substitute(sig.RetType, calledMethod));
		}

		static bool HasSameSignatureAsCtor(MethodSig proxySig, IMethod ctor) {
			if (ctor.MethodSig.IsVarArg || !HasSameParams(proxySig, ctor, 0))
				return false;
			return new SigComparer(SigComparerOptions.IgnoreModifiers).Equals((IType)ctor.DeclaringType, (IType)proxySig.RetType) ||
				(IsReferenceType(proxySig.RetType) && !IsValueType(ctor.DeclaringType));
		}

		static bool HasSameParams(MethodSig proxySig, IMethod calledMethod, int thisCount) {
			var calledParams = calledMethod.MethodSig.Params;
			if (proxySig.Params.Count != calledParams.Count + thisCount)
				return false;
			for (int i = 0; i < calledParams.Count; i++) {
				if (!IsSameStackType(proxySig.Params[i + thisCount], Substitute(calledParams[i], calledMethod)))
					return false;
			}
			return true;
		}

		static bool IsThisType(TypeSig proxyParam, ITypeDefOrRef declaringType) {
			var comparer = new SigComparer(SigComparerOptions.IgnoreModifiers);
			if (proxyParam.RemovePinnedAndModifiers() is ByRefSig byRef)
				return comparer.Equals((IType)declaringType, (IType)byRef.Next);
			return IsReferenceType(proxyParam) && !IsValueType(declaringType);
		}

		// Replaces the called method's generic parameters with the generic arguments used by the proxy
		static TypeSig Substitute(TypeSig type, IMethod calledMethod) {
			var typeArgs = (calledMethod.DeclaringType.ToTypeSig() as GenericInstSig)?.GenericArguments;
			var methodArgs = (calledMethod as MethodSpec)?.GenericInstMethodSig?.GenericArguments;
			return GenericArgsSubstitutor.Create(type, typeArgs, methodArgs);
		}

		// A proxy with other types could also convert the value, eg. truncate an int to a byte. Reference types
		// are never converted.
		static bool IsSameStackType(TypeSig a, TypeSig b) {
			if (a == null || b == null)
				return false;
			if (new SigComparer(SigComparerOptions.IgnoreModifiers).Equals(a, b))
				return true;
			return IsReferenceType(a) && IsReferenceType(b);
		}

		static bool IsReferenceType(TypeSig type) {
			type = type.RemovePinnedAndModifiers();
			switch (type.GetElementType()) {
			case ElementType.String:
			case ElementType.Object:
			case ElementType.Class:
			case ElementType.Array:
			case ElementType.SZArray:
				return true;
			case ElementType.GenericInst:
				return !type.IsValueType;
			default:
				return false;
			}
		}

		static bool IsValueType(ITypeDefOrRef type) => type.ToTypeSig().RemovePinnedAndModifiers().IsValueType;

		/// <summary>
		/// Replaces all calls to proxies in <paramref name="method"/>. Returns true if the method was modified.
		/// </summary>
		public bool Inline(MethodDef method) {
			if (proxies.Count == 0)
				return false;

			bool modified = false;
			var instrs = method.Body.Instructions;
			for (int i = 0; i < instrs.Count; i++) {
				var instr = instrs[i];
				// The prefix, eg. tail., could be invalid if it's followed by the new instruction
				if (i > 0 && instrs[i - 1].OpCode.OpCodeType == OpCodeType.Prefix)
					continue;
				for (int depth = 0; depth < MAX_PROXY_DEPTH; depth++) {
					if (!InlineCall(method, instr))
						break;
					modified = true;
				}
			}
			return modified;
		}

		bool InlineCall(MethodDef caller, Instruction instr) {
			if (instr.OpCode.Code != Code.Call || !(instr.Operand is IMethod calledMethod))
				return false;
			var proxy = calledMethod.ResolveMethodDef();
			if (proxy == null || !proxies.TryGetValue(proxy, out var call))
				return false;
			if (proxy.DeclaringType != caller.DeclaringType && HasPreciseStaticConstructor(proxy.DeclaringType))
				return false;

			var operand = (IMethod)call.Operand;
			if (proxy.DeclaringType.HasGenericParameters) {
				if (calledMethod.DeclaringType.ToTypeSig() is GenericInstSig git)
					operand = SubstituteOperand(operand, git);
				else if (proxy.DeclaringType != caller.DeclaringType)
					return false;
			}
			accessChecker.UserType = caller.DeclaringType;
			if (operand == null || accessChecker.CanAccess(operand) == false)
				return false;

			instr.OpCode = call.OpCode;
			instr.Operand = operand;
			inlinedProxies.Add(proxy);
			return true;
		}

		// Replaces the generic parameters of the proxy's type with the generic arguments used by the caller. The
		// signature isn't modified: its generic parameters belong to the called method and its type.
		// (GenericArgsSubstitutor.Create(IMethod) replaces them too so its result can't be used as an operand.)
		IMethod SubstituteOperand(IMethod method, GenericInstSig git) {
			switch (method) {
			case MethodSpec spec:
				if (spec.GenericInstMethodSig == null || !(SubstituteOperand(spec.Method, git) is IMethodDefOrRef genericMethod))
					return null;
				var args = new List<TypeSig>();
				foreach (var arg in spec.GenericInstMethodSig.GenericArguments)
					args.Add(GenericArgsSubstitutor.Create(arg, git.GenericArguments));
				return new MethodSpecUser(genericMethod, new GenericInstMethodSig(args));

			case MemberRef memberRef:
				if (!(memberRef.Class is TypeSpec typeSpec))
					return memberRef;
				return new MemberRefUser(module, memberRef.Name, memberRef.MethodSig, GenericArgsSubstitutor.Create(typeSpec, git));

			case MethodDef methodDef:
				return methodDef.DeclaringType.HasGenericParameters ? null : methodDef;

			default:
				return null;
			}
		}

		// Calling the proxy also runs its type's static constructor, unless the type is beforefieldinit
		static bool HasPreciseStaticConstructor(TypeDef type) => !type.IsBeforeFieldInit && type.FindStaticConstructor() != null;

		/// <summary>
		/// Removes the proxies that have been inlined if nothing else, eg. a delegate, uses them
		/// </summary>
		public void RemoveUnusedProxies() {
			if (inlinedProxies.Count == 0)
				return;

			var referenced = new HashSet<MethodDef>();
			foreach (var type in module.GetTypes()) {
				foreach (var method in type.Methods) {
					if (!method.HasBody)
						continue;
					foreach (var instr in method.Body.Instructions) {
						if (instr.Operand is IMethod operand && operand.ResolveMethodDef() is MethodDef operandDef)
							referenced.Add(operandDef);
					}
				}
			}

			bool hasFriends = module.Assembly != null &&
				module.Assembly.CustomAttributes.IsDefined("System.Runtime.CompilerServices.InternalsVisibleToAttribute");
			foreach (var proxy in inlinedProxies) {
				// It's null if the deobfuscator already removed it
				if (proxy.DeclaringType == null || referenced.Contains(proxy))
					continue;
				// Property and event methods are referenced by the property or event
				if (proxy.SemanticsAttributes != 0 || IsVisibleOutsideAssembly(proxy, hasFriends))
					continue;
				proxy.DeclaringType.Methods.Remove(proxy);
			}
		}

		static bool IsVisibleOutsideAssembly(MethodDef method, bool hasFriends) {
			switch (method.Access) {
			case MethodAttributes.Public:
			case MethodAttributes.Family:
			case MethodAttributes.FamORAssem:
				break;
			case MethodAttributes.Assembly:
			case MethodAttributes.FamANDAssem:
				if (!hasFriends)
					return false;
				break;
			default:
				return false;
			}
			for (var type = method.DeclaringType; type != null; type = type.DeclaringType) {
				switch (type.Visibility) {
				case TypeAttributes.Public:
				case TypeAttributes.NestedPublic:
				case TypeAttributes.NestedFamily:
				case TypeAttributes.NestedFamORAssem:
					break;
				case TypeAttributes.NestedPrivate:
					return false;
				default:
					if (!hasFriends)
						return false;
					break;
				}
			}
			return true;
		}
	}
}
