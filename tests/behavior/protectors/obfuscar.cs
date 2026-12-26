// Cleaned with -p ob --strtyp none. The strings aren't decrypted, so the encrypted data can't be changed.
using System;
using System.Text;

sealed class Strings {
	// "obfuscar", each char ^ index ^ 170
	static byte[] data = new byte[] { 197, 201, 206, 220, 221, 204, 205, 223 };
	static Strings() {
		for (int i = 0; i < data.Length; i++)
			data[i] = (byte)(data[i] ^ i ^ 170);
	}
	static string Get(int id, int index, int count) { return Encoding.UTF8.GetString(data, index, count); }
	public static string A() { return Get(0, 0, 8); }
}

static class Program {
	static void Main() { Console.WriteLine(Strings.A()); }
}
