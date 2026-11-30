using System.Buffers.Binary;
using System.Text;

namespace SkyModel.Core.Icons;

/// <summary>
/// Parses the NetEase <c>UIPackedAtlas.lua.luac</c> bytecode into an
/// icon -&gt; atlas -&gt; uv map. The CN build diverges from vanilla Lua 5.2:
/// string lengths are 4-byte ints, and opcodes are remapped
/// (7 = LOADK, 12 = SELF, 16 = SETTABLE).
/// </summary>
public static class LuacAtlasParser
{
    private const uint OpLoadK = 7;
    private const uint OpSelf = 12;
    private const uint OpSetTable = 16;
    private const int MaxChunkDepth = 64;

    private sealed class Reader
    {
        private readonly byte[] _data;

        public Reader(byte[] data)
        {
            _data = data;
        }

        public int Position { get; set; }

        public int Length => _data.Length;

        public void Ensure(int count)
        {
            if (count < 0 || Position > _data.Length - count)
            {
                throw new InvalidDataException("Lua 字节码数据不完整");
            }
        }

        public byte U8()
        {
            Ensure(1);
            return _data[Position++];
        }

        public uint U32()
        {
            Ensure(4);
            var value = BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan(Position, 4));
            Position += 4;
            return value;
        }

        public int I32()
        {
            Ensure(4);
            var value = BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan(Position, 4));
            Position += 4;
            return value;
        }

        public double Double()
        {
            Ensure(8);
            var bits = BinaryPrimitives.ReadInt64LittleEndian(_data.AsSpan(Position, 8));
            Position += 8;
            return BitConverter.Int64BitsToDouble(bits);
        }

        public void Skip(int count)
        {
            Ensure(count);
            Position += count;
        }

        public string Utf8String()
        {
            var size = U32();
            if (size == 0)
            {
                return string.Empty;
            }

            if (size > int.MaxValue)
            {
                throw new InvalidDataException("Lua 字符串长度越界");
            }

            var length = (int)size;
            Ensure(length);
            var span = _data.AsSpan(Position, length);
            Position += length;
            var nul = span.IndexOf((byte)0);
            if (nul >= 0)
            {
                span = span[..nul];
            }

            return Encoding.UTF8.GetString(span);
        }
    }

    public static Dictionary<string, SkyAtlasRegion> Parse(byte[] data)
    {
        if (data.Length < 18
            || data[0] != 0x1b
            || data[1] != 0x4c
            || data[2] != 0x75
            || data[3] != 0x61)
        {
            throw new InvalidDataException("不是 Lua 字节码文件");
        }

        if (data[4] != 0x52)
        {
            throw new InvalidDataException($"仅支持 Lua 5.2 字节码，得到 0x{data[4]:x2}");
        }

        var reader = new Reader(data) { Position = 18 };
        var (constants, code) = ParseMain(reader);
        return ExtractRegions(constants, code);
    }

    private static (object?[] Constants, uint[] Code) ParseMain(Reader reader)
    {
        reader.I32();
        reader.I32();
        reader.U8();
        reader.U8();
        reader.U8();

        var codeCount = reader.U32();
        if (codeCount > int.MaxValue)
        {
            throw new InvalidDataException("Lua 指令数量越界");
        }

        var code = new uint[codeCount];
        for (var index = 0; index < code.Length; index++)
        {
            code[index] = reader.U32();
        }

        var constants = ReadConstants(reader);
        SkipProtos(reader, 0);
        SkipTrailer(reader);
        return (constants, code);
    }

    private static object?[] ReadConstants(Reader reader)
    {
        var count = reader.U32();
        if (count > int.MaxValue)
        {
            throw new InvalidDataException("Lua 常量数量越界");
        }

        var constants = new object?[count];
        for (var index = 0; index < constants.Length; index++)
        {
            var type = reader.U8();
            constants[index] = type switch
            {
                0 => null,
                1 => reader.U8() != 0,
                3 => reader.Double(),
                4 => reader.Utf8String(),
                _ => throw new InvalidDataException($"未知的 Lua 常量类型 {type}"),
            };
        }

        return constants;
    }

    private static void SkipProtos(Reader reader, int depth)
    {
        if (depth > MaxChunkDepth)
        {
            throw new InvalidDataException("Lua 函数嵌套过深");
        }

        var count = reader.U32();
        if (count > int.MaxValue)
        {
            throw new InvalidDataException("Lua 子函数数量越界");
        }

        for (var index = 0; index < count; index++)
        {
            SkipChunk(reader, depth + 1);
        }
    }

    private static void SkipChunk(Reader reader, int depth)
    {
        if (depth > MaxChunkDepth)
        {
            throw new InvalidDataException("Lua 函数嵌套过深");
        }

        reader.I32();
        reader.I32();
        reader.U8();
        reader.U8();
        reader.U8();

        var codeCount = reader.U32();
        if (codeCount > int.MaxValue)
        {
            throw new InvalidDataException("Lua 指令数量越界");
        }

        reader.Skip(4 * (int)codeCount);
        ReadConstants(reader);
        SkipProtos(reader, depth);
        SkipTrailer(reader);
    }

    private static void SkipTrailer(Reader reader)
    {
        var upvalueCount = reader.U32();
        if (upvalueCount > int.MaxValue)
        {
            throw new InvalidDataException("Lua upvalue 数量越界");
        }

        reader.Skip(2 * (int)upvalueCount);
        reader.Utf8String();

        var lineCount = reader.U32();
        if (lineCount > int.MaxValue)
        {
            throw new InvalidDataException("Lua 行号数量越界");
        }

        reader.Skip(4 * (int)lineCount);

        var localCount = reader.U32();
        if (localCount > int.MaxValue)
        {
            throw new InvalidDataException("Lua 局部变量数量越界");
        }

        for (var index = 0; index < localCount; index++)
        {
            reader.Utf8String();
            reader.U32();
            reader.U32();
        }

        var upvalueNameCount = reader.U32();
        if (upvalueNameCount > int.MaxValue)
        {
            throw new InvalidDataException("Lua upvalue 名称数量越界");
        }

        for (var index = 0; index < upvalueNameCount; index++)
        {
            reader.Utf8String();
        }
    }

    private static Dictionary<string, SkyAtlasRegion> ExtractRegions(object?[] constants, uint[] code)
    {
        var regions = new Dictionary<string, SkyAtlasRegion>(StringComparer.Ordinal);

        for (var index = 0; index < code.Length; index++)
        {
            var instruction = code[index];
            if ((instruction & 0x3f) != OpSelf)
            {
                continue;
            }

            if (KRk(constants, (instruction >> 14) & 0x1ff) is not string resource
                || resource != "resource")
            {
                continue;
            }

            if (index + 3 >= code.Length || (code[index + 3] & 0x3f) != OpLoadK)
            {
                continue;
            }

            var icon = ConstantAt(constants, KBx(code[index + 3]));
            if (icon is not string iconName || !iconName.StartsWith("Ui", StringComparison.Ordinal))
            {
                continue;
            }

            if (index + 6 >= code.Length)
            {
                continue;
            }

            string atlas;
            int uvStart;
            var atlasInstruction = code[index + 6];
            var atlasOp = atlasInstruction & 0x3f;
            if (atlasOp == OpSetTable)
            {
                if (KRk(constants, (atlasInstruction >> 14) & 0x1ff) is not string atlasName)
                {
                    continue;
                }

                atlas = atlasName;
                uvStart = index + 8;
            }
            else if (atlasOp == OpLoadK)
            {
                if (ConstantAt(constants, KBx(atlasInstruction)) is not string atlasName)
                {
                    continue;
                }

                atlas = atlasName;
                uvStart = index + 9;
            }
            else
            {
                continue;
            }

            if (!atlas.StartsWith("UIPackedAtlas", StringComparison.Ordinal))
            {
                continue;
            }

            var uv = new float[4];
            var complete = true;
            for (var offset = 0; offset < 4; offset++)
            {
                var target = uvStart + offset;
                if (target >= code.Length || (code[target] & 0x3f) != OpLoadK)
                {
                    complete = false;
                    break;
                }

                if (ConstantAt(constants, KBx(code[target])) is not double value)
                {
                    complete = false;
                    break;
                }

                uv[offset] = (float)value;
            }

            if (!complete)
            {
                continue;
            }

            regions[iconName] = new SkyAtlasRegion(atlas, uv);
        }

        return regions;
    }

    private static object? ConstantAt(object?[] constants, int index)
    {
        return index >= 0 && index < constants.Length ? constants[index] : null;
    }

    private static int KBx(uint instruction)
    {
        return (int)((instruction >> 14) & 0x3ffff);
    }

    private static object? KRk(object?[] constants, uint field)
    {
        if (field < 256)
        {
            return null;
        }

        var index = (int)field - 256;
        return index >= 0 && index < constants.Length ? constants[index] : null;
    }
}
