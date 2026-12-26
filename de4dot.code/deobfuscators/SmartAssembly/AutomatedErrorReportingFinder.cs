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

namespace de4dot.code.deobfuscators.SmartAssembly {
	// SmartAssembly adds a try/catch to a method. The handler packs the locals and args and throws the exception again.
	// A handler is removed if the called method is a reporter and the handler doesn't swallow the exception. If it's
	// swallowed (also by SA's handler in the entry point), the program could crash without the handler, so it's kept.
	class AutomatedErrorReportingFinder : ExceptionLoggerRemover {
		readonly ModuleDefMD module;
		readonly Dictionary<MethodDef, bool> reporters = new Dictionary<MethodDef, bool>();

		protected override bool HasExceptionLoggers => reporters.Count != 0;
		public AutomatedErrorReportingFinder(ModuleDefMD module) => this.module = module;

		public void Find() {
			foreach (var type in module.GetTypes()) {
				foreach (var method in type.Methods) {
					if (IsCore(method) || GetCoreOfHelper(method) != null)
						reporters[method] = true;
				}
			}
		}

		protected override bool CanRemove(Blocks blocks, HandlerBlock handler, IMethod calledMethod) {
			var method = DotNetUtils.GetMethod2(module, calledMethod);
			if (method == null || !reporters.ContainsKey(method))
				return false;
			bool swallows = false;
			foreach (var bb in handler.BaseBlocks) {
				var block = (Block)bb;
				foreach (var instr in block.Instructions) {
					if (instr.OpCode.Code == Code.Ldstr)
						return Keep(blocks);	// A message: written by the developer
				}
				swallows |= block.LastInstr.IsLeave();
			}
			if (swallows && !NeverReturns(method, 0))
				return Keep(blocks);
			return true;
		}

		bool Keep(Blocks blocks) {
			Logger.v("Kept an exception handler that could be the program's own. Method: {0:X8}", blocks.Method.MDToken.ToInt32());
			return false;
		}

		// (Exception[, int], object[]) or (int, Exception, object[])
		static bool IsCore(MethodDef method) {
			int index = GetFirstObjectIndex(method);
			var sig = method.MethodSig;
			return index > 0 && sig.Params.Count == index + 1 && sig.Params[index].GetFullName() == "System.Object[]";
		}

		// (Exception[, int], object, object, ...) that calls the core method once and nothing else in the module
		MethodDef GetCoreOfHelper(MethodDef method) {
			int index = GetFirstObjectIndex(method);
			if (index <= 0)
				return null;
			for (int i = index; i < method.MethodSig.Params.Count; i++) {
				if (method.MethodSig.Params[i].GetElementType() != ElementType.Object)
					return null;
			}
			MethodDef core = null;
			foreach (var called in DotNetUtils.GetMethodCalls(method)) {
				var def = DotNetUtils.GetMethod2(module, called);
				if (def == null || core != null || !IsCore(def))
					return null;
				core = def;
			}
			return core;
		}

		static int GetFirstObjectIndex(MethodDef method) {
			if (!method.IsStatic || !method.HasBody || method.HasGenericParameters || method.IsConstructor)
				return -1;
			var sig = method.MethodSig;
			var ret = sig.RetType.GetFullName();
			if (sig.Params.Count == 0 || (ret != "System.Void" && ret != "System.Exception"))
				return -1;
			var p0 = sig.Params[0].GetFullName();
			var p1 = sig.Params.Count < 2 ? "" : sig.Params[1].GetFullName();
			if (p0 == "System.Exception")
				return p1 == "System.Int32" ? 2 : 1;
			return p0 == "System.Int32" && p1 == "System.Exception" ? 2 : -1;
		}

		bool NeverReturns(MethodDef method, int depth) {
			if (method == null || !method.HasBody || depth > 2)
				return false;
			foreach (var instr in method.Body.Instructions) {
				if (instr.OpCode.Code == Code.Ret) {
					foreach (var called in DotNetUtils.GetMethodCalls(method)) {
						var def = DotNetUtils.GetMethod2(module, called);
						if (def != null && IsCore(def) && NeverReturns(def, depth + 1))
							return true;
					}
					return false;
				}
			}
			return true;
		}
	}
}
