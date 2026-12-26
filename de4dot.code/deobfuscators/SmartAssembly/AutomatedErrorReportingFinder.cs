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
	// The base class keeps the handlers that swallow it, also SA's handler in the entry point.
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

		protected override bool IsExceptionLogger(IMethod method) {
			var def = DotNetUtils.GetMethod2(module, method);
			return def != null && reporters.ContainsKey(def);
		}

		// If there's a string, it's a message that was written by the developer
		protected override bool IsLoggerHandler(HandlerBlock handler) {
			foreach (var bb in handler.BaseBlocks) {
				foreach (var instr in ((Block)bb).Instructions) {
					if (instr.OpCode.Code == Code.Ldstr)
						return false;
				}
			}
			return true;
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
	}
}
