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

using System.IO;
using System.Text;

namespace de4dot.code.deobfuscators {
	// Reads and writes the few BinaryFormatter objects that the protectors use, see [MS-NRBF]. BinaryFormatter itself
	// isn't used: it doesn't exist in .NET 9 and later, and it can run code that's in the untrusted data.
	public static class BinaryFormatterData {
		const string SystemDrawing = "System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a";
		const int RootId = 1, LibraryId = 2, DataId = 3, SizeId = -4;
		static readonly UTF8Encoding utf8 = new UTF8Encoding(false, true);

		enum RecordType : byte {
			SerializedStreamHeader = 0,
			ClassWithMembersAndTypes = 5,
			MemberReference = 9,
			MessageEnd = 11,
			BinaryLibrary = 12,
			ArraySinglePrimitive = 15,
		}

		enum BinaryType : byte {
			Primitive = 0,
			Class = 4,
			PrimitiveArray = 7,
		}

		enum PrimitiveType : byte {
			Boolean = 1,
			Byte = 2,
			Char = 3,
			Double = 6,
			Int16 = 7,
			Int32 = 8,
			Int64 = 9,
			SByte = 10,
			Single = 11,
			UInt16 = 14,
			UInt32 = 15,
			UInt64 = 16,
		}

		// Returns the elements of a serialized array, in the same layout as in memory
		public static byte[] ReadPrimitiveArray(byte[] data, int elemSize) {
			var reader = new BinaryReader(new MemoryStream(data), utf8);
			if ((RecordType)reader.ReadByte() != RecordType.SerializedStreamHeader)
				throw new InvalidDataException("Not BinaryFormatter data");
			int rootId = reader.ReadInt32();
			reader.ReadInt32();	// header id
			if (reader.ReadInt32() != 1 || reader.ReadInt32() != 0)
				throw new InvalidDataException("Unknown BinaryFormatter version");

			var recordType = (RecordType)reader.ReadByte();
			if (recordType != RecordType.ArraySinglePrimitive || reader.ReadInt32() != rootId)
				throw new InvalidDataException($"The root object isn't a primitive array. Record type: {recordType}");
			int length = reader.ReadInt32();
			var type = (PrimitiveType)reader.ReadByte();
			if (GetSize(type) != elemSize)
				throw new InvalidDataException($"Invalid array element type: {type}");
			// An element needs at least one byte. Check it before memory is allocated.
			if (length < 0 || length > data.Length - reader.BaseStream.Position)
				throw new InvalidDataException("Invalid array length");

			var elements = type == PrimitiveType.Char ?
				Encoding.Unicode.GetBytes(reader.ReadChars(length)) :
				reader.ReadBytes(checked(length * elemSize));
			if (elements.Length != length * elemSize)
				throw new InvalidDataException("Invalid array length");
			return elements;
		}

		static int GetSize(PrimitiveType type) {
			switch (type) {
			case PrimitiveType.Boolean:
			case PrimitiveType.Byte:
			case PrimitiveType.SByte:
				return 1;
			case PrimitiveType.Char:
			case PrimitiveType.Int16:
			case PrimitiveType.UInt16:
				return 2;
			case PrimitiveType.Int32:
			case PrimitiveType.UInt32:
			case PrimitiveType.Single:
				return 4;
			case PrimitiveType.Int64:
			case PrimitiveType.UInt64:
			case PrimitiveType.Double:
				return 8;
			default:
				return -1;
			}
		}

		public static void WriteCharArray(Stream stream, char[] chars) {
			var writer = WriteHeader(stream);
			WriteArrayHeader(writer, RootId, chars.Length, PrimitiveType.Char);
			writer.Write(chars);
			WriteEnd(writer);
		}

		// data: an image file, eg. png
		public static void WriteBitmap(Stream stream, byte[] data) {
			var writer = WriteHeader(stream);
			WriteDrawingClass(writer, "System.Drawing.Bitmap", "Data");
			writer.Write((byte)BinaryType.PrimitiveArray);
			writer.Write((byte)PrimitiveType.Byte);
			writer.Write(LibraryId);
			WriteDataReference(writer);
			WriteByteArray(writer, data);
			WriteEnd(writer);
		}

		// data: an ico file
		public static void WriteIcon(Stream stream, byte[] data) {
			var writer = WriteHeader(stream);
			WriteDrawingClass(writer, "System.Drawing.Icon", "IconData", "IconSize");
			writer.Write((byte)BinaryType.PrimitiveArray);
			writer.Write((byte)BinaryType.Class);
			writer.Write((byte)PrimitiveType.Byte);
			writer.Write("System.Drawing.Size");
			writer.Write(LibraryId);
			writer.Write(LibraryId);
			WriteDataReference(writer);

			// 0x0 = the default size, it's what Icon(Stream) uses
			WriteClass(writer, SizeId, "System.Drawing.Size", "width", "height");
			writer.Write((byte)BinaryType.Primitive);
			writer.Write((byte)BinaryType.Primitive);
			writer.Write((byte)PrimitiveType.Int32);
			writer.Write((byte)PrimitiveType.Int32);
			writer.Write(LibraryId);
			writer.Write(0);
			writer.Write(0);

			WriteByteArray(writer, data);
			WriteEnd(writer);
		}

		static BinaryWriter WriteHeader(Stream stream) {
			var writer = new BinaryWriter(stream, utf8);
			writer.Write((byte)RecordType.SerializedStreamHeader);
			writer.Write(RootId);
			writer.Write(-1);	// header id
			writer.Write(1);	// major version
			writer.Write(0);	// minor version
			return writer;
		}

		static void WriteDrawingClass(BinaryWriter writer, string name, params string[] members) {
			writer.Write((byte)RecordType.BinaryLibrary);
			writer.Write(LibraryId);
			writer.Write(SystemDrawing);
			WriteClass(writer, RootId, name, members);
		}

		static void WriteClass(BinaryWriter writer, int id, string name, params string[] members) {
			writer.Write((byte)RecordType.ClassWithMembersAndTypes);
			writer.Write(id);
			writer.Write(name);
			writer.Write(members.Length);
			foreach (var member in members)
				writer.Write(member);
		}

		static void WriteDataReference(BinaryWriter writer) {
			writer.Write((byte)RecordType.MemberReference);
			writer.Write(DataId);
		}

		static void WriteByteArray(BinaryWriter writer, byte[] data) {
			WriteArrayHeader(writer, DataId, data.Length, PrimitiveType.Byte);
			writer.Write(data);
		}

		static void WriteArrayHeader(BinaryWriter writer, int id, int length, PrimitiveType type) {
			writer.Write((byte)RecordType.ArraySinglePrimitive);
			writer.Write(id);
			writer.Write(length);
			writer.Write((byte)type);
		}

		static void WriteEnd(BinaryWriter writer) {
			writer.Write((byte)RecordType.MessageEnd);
			writer.Flush();
		}
	}
}
