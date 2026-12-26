using System.Text;
using de4dot.code.deobfuscators;

namespace de4dot.blocks.tests;

[TestClass]
public class BinaryFormatterDataTests {
	// The 17 bytes header, ArraySinglePrimitive (15), object id 1, length, element type, elements, MessageEnd (11)
	static byte[] Serialize(byte type, int length, byte[] elements) {
		var stream = new MemoryStream();
		var writer = new BinaryWriter(stream);
		writer.Write(new byte[] { 0, 1, 0, 0, 0, 255, 255, 255, 255, 1, 0, 0, 0, 0, 0, 0, 0, 15, 1, 0, 0, 0 });
		writer.Write(length);
		writer.Write(type);
		writer.Write(elements);
		writer.Write((byte)11);
		return stream.ToArray();
	}

	static void Check(byte type, Array array, int elemSize) {
		var expected = new byte[array.Length * elemSize];
		Buffer.BlockCopy(array, 0, expected, 0, expected.Length);
		var elements = array is char[] chars ? Encoding.UTF8.GetBytes(chars) : expected;
		var data = Serialize(type, array.Length, elements);
		CollectionAssert.AreEqual(expected, BinaryFormatterData.ReadPrimitiveArray(data, elemSize), array.GetType().Name);
#if NETFRAMEWORK
		CollectionAssert.AreEqual(BinaryFormatterSerialize(array), data, $"{array.GetType().Name}: not the same as BinaryFormatter");
#endif
	}

	[TestMethod]
	public void ReadsAllPrimitiveArrays() {
		Check(1, new[] { true, false, true }, 1);
		Check(2, new byte[] { 1, 200, 0 }, 1);
		Check(3, "a\u015F\u20AC\0Z".ToCharArray(), 2);
		Check(6, new[] { Math.PI, -0.0 }, 8);
		Check(7, new short[] { -5, 300 }, 2);
		Check(8, new[] { int.MinValue, 7 }, 4);
		Check(9, new[] { long.MinValue, 7 }, 8);
		Check(10, new sbyte[] { -1, 5 }, 1);
		Check(11, new[] { 1.5f, -2f }, 4);
		Check(14, new ushort[] { 65000 }, 2);
		Check(15, new uint[] { 4000000000 }, 4);
		Check(16, new[] { ulong.MaxValue }, 8);
		Check(8, new int[0], 4);
	}

	[TestMethod]
	public void RejectsInvalidData() {
		var notAnArray = Serialize(8, 1, new byte[4]);
		notAnArray[17] = 5;	// ClassWithMembersAndTypes
		Assert.ThrowsExactly<InvalidDataException>(() => { BinaryFormatterData.ReadPrimitiveArray(notAnArray, 4); });
		Assert.ThrowsExactly<InvalidDataException>(() => { BinaryFormatterData.ReadPrimitiveArray(Serialize(8, int.MaxValue, new byte[4]), 4); });
		Assert.ThrowsExactly<InvalidDataException>(() => { BinaryFormatterData.ReadPrimitiveArray(Serialize(8, 3, new byte[4]), 4); });
		Assert.ThrowsExactly<InvalidDataException>(() => { BinaryFormatterData.ReadPrimitiveArray(Serialize(8, 1, new byte[4]), 8); });
	}

	[TestMethod]
	public void WritesCharArray() {
		var chars = "a\u015F\u20AC".ToCharArray();
		var stream = new MemoryStream();
		BinaryFormatterData.WriteCharArray(stream, chars);
		CollectionAssert.AreEqual(Serialize(3, chars.Length, Encoding.UTF8.GetBytes(chars)), stream.ToArray());
	}

#if NETFRAMEWORK
	static byte[] BinaryFormatterSerialize(object value) {
		var stream = new MemoryStream();
		new System.Runtime.Serialization.Formatters.Binary.BinaryFormatter().Serialize(stream, value);
		return stream.ToArray();
	}

	static object BinaryFormatterDeserialize(MemoryStream stream) {
		stream.Position = 0;
		var value = new System.Runtime.Serialization.Formatters.Binary.BinaryFormatter().Deserialize(stream);
		Assert.AreEqual(stream.Length, stream.Position);
		return value;
	}

	[TestMethod]
	public void BinaryFormatterReadsBitmap() {
		var png = new MemoryStream();
		using (var bitmap = new System.Drawing.Bitmap(3, 2)) {
			bitmap.SetPixel(2, 1, System.Drawing.Color.Red);
			bitmap.Save(png, System.Drawing.Imaging.ImageFormat.Png);
		}
		var stream = new MemoryStream();
		BinaryFormatterData.WriteBitmap(stream, png.ToArray());
		using var result = (System.Drawing.Bitmap)BinaryFormatterDeserialize(stream);
		Assert.AreEqual(new System.Drawing.Size(3, 2), result.Size);
		Assert.AreEqual(System.Drawing.Color.Red.ToArgb(), result.GetPixel(2, 1).ToArgb());
	}

	[TestMethod]
	public void WritesTheSameIconAsBinaryFormatter() {
		var ico = new MemoryStream();
		System.Drawing.SystemIcons.Application.Save(ico);
		var stream = new MemoryStream();
		BinaryFormatterData.WriteIcon(stream, ico.ToArray());
		using var expected = new System.Drawing.Icon(new MemoryStream(ico.ToArray()));
		CollectionAssert.AreEqual(BinaryFormatterSerialize(expected), stream.ToArray(), BitConverter.ToString(BinaryFormatterSerialize(expected), 0, 400));
		using var result = (System.Drawing.Icon)BinaryFormatterDeserialize(stream);
		Assert.AreEqual(expected.Size, result.Size);
	}
#endif
}
