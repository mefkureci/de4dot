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

using dnlib.DotNet;
using dnlib.DotNet.Emit;
using de4dot.blocks;

namespace de4dot.code.deobfuscators {
	public class ExceptionLoggerRemover {
		MethodDefAndDeclaringTypeDict<bool> exceptionLoggerMethods = new MethodDefAndDeclaringTypeDict<bool>();

		public int NumRemovedExceptionLoggers { get; set; }

		public void Add(MethodDef exceptionLogger) => exceptionLoggerMethods.Add(exceptionLogger, true);

		bool Find(Blocks blocks, out TryBlock tryBlock) {
			tryBlock = null;

			foreach (var bb in blocks.MethodBlocks.BaseBlocks) {
				tryBlock = bb as TryBlock;
				if (tryBlock == null)
					continue;
				if (tryBlock.TryHandlerBlocks.Count != 1)
					continue;
				var catchBlock = tryBlock.TryHandlerBlocks[0];
				if (catchBlock.HandlerType != ExceptionHandlerType.Catch ||
					catchBlock.CatchType.FullName != "System.Exception") {
					continue;
				}
				if (catchBlock.BaseBlocks.Count != 1)
					continue;
				var handlerBlock = catchBlock.BaseBlocks[0] as HandlerBlock;
				if (handlerBlock == null)
					continue;

				int calls = 0;
				Instr callInstr = null;
				bool failed = false;
				foreach (var bb2 in handlerBlock.BaseBlocks) {
					var block = bb2 as Block;
					if (block == null) {
						failed = true;
						break;
					}
					foreach (var instr in block.Instructions) {
						switch (instr.OpCode.Code) {
						case Code.Call:
						case Code.Calli:
						case Code.Callvirt:
							calls++;
							callInstr = instr;
							break;
						}
					}
				}
				if (failed || calls != 1 || callInstr.OpCode.Code != Code.Call)
					continue;
				var calledMethod = callInstr.Operand as IMethod;
				if (calledMethod == null)
					continue;
				if (!IsExceptionLogger(calledMethod))
					continue;
				if (!IsLoggerHandler(handlerBlock) || SwallowsException(blocks, handlerBlock, calledMethod)) {
					Logger.v("Kept an exception handler that could be the program's own. Method: {0:X8}", blocks.Method.MDToken.ToInt32());
					continue;
				}

				return true;
			}

			return false;
		}

		protected virtual bool IsExceptionLogger(IMethod method) => exceptionLoggerMethods.Find(method);
		protected virtual bool IsLoggerHandler(HandlerBlock handler) => true;
		protected virtual bool HasExceptionLoggers => exceptionLoggerMethods.Count != 0;

		// If the exception doesn't leave the handler, the program could crash without the handler
		static bool SwallowsException(Blocks blocks, HandlerBlock handler, IMethod calledMethod) {
			foreach (var bb in handler.BaseBlocks) {
				if (((Block)bb).LastInstr.IsLeave())
					return !NeverReturns(blocks.Method.Module, calledMethod, 0);
			}
			return false;
		}

		// Returns true if it always throws, or if it's a simple method that calls a method that always throws
		static bool NeverReturns(ModuleDef module, IMethod calledMethod, int depth) {
			var method = DotNetUtils.GetMethod2(module, calledMethod);
			if (method == null || !method.HasBody || depth > 2)
				return false;
			bool returns = false, branches = method.Body.HasExceptionHandlers;
			foreach (var instr in method.Body.Instructions) {
				returns |= instr.OpCode.Code == Code.Ret || instr.OpCode.Code == Code.Jmp;
				branches |= instr.OpCode.FlowControl == FlowControl.Branch || instr.OpCode.FlowControl == FlowControl.Cond_Branch;
			}
			if (!returns)
				return true;
			if (branches)
				return false;
			foreach (var called in DotNetUtils.GetMethodCalls(method)) {
				if (NeverReturns(module, called, depth + 1))
					return true;
			}
			return false;
		}

		public bool Remove(Blocks blocks) {
			if (!HasExceptionLoggers)
				return false;

			if (!Find(blocks, out var tryBlock))
				return false;

			blocks.MethodBlocks.RemoveTryBlock(tryBlock);
			NumRemovedExceptionLoggers++;
			return true;
		}
	}
}
