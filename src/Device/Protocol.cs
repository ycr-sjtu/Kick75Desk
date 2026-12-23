using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace KickDesk
{
    internal interface IDevice
    {
        byte[] Read(int command, int offset, int length, int mode = 0);

        void Write(int command, int offset, byte[] value, int mode = 0);
    }
    internal sealed class Protocol : IDevice
    {
        readonly Func<byte[], byte[]> exchange;
        readonly byte session;

        public Protocol(Func<byte[], byte[]> transport)
        {
            exchange = transport;
            var nonce = new byte[56];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(nonce);
            }
            byte[] reply = Send(0xee, 0, 0, nonce);
            session = reply[4];
            for (int i = 4; i < 8; i++)
                if (reply[i] != session)
                    throw Invalid(0xee);
            for (int i = 0; i < nonce.Length; i++)
                if ((reply[8 + i] ^ session) != nonce[i])
                    throw Invalid(0xee);
        }

        static IOException Invalid(int cmd)
        {
            return new IOException("键盘响应校验失败 (" + cmd.ToString("X2") + ")，请关闭其他配置工具后重读。");
        }

        static byte Sum(byte[] packet)
        {
            return unchecked((byte)packet.Skip(4).Sum(v => (int)v));
        }

        byte[] Send(int cmd, int address, int count, byte[] payload, int mode = 0)
        {
            if (mode != 0 && (mode != 1 || (cmd != 0xd5 && cmd != 0xd6 && cmd != 0xe1 && cmd != 0xe2 && cmd != 0xd8)))
                throw new ArgumentException();
            if (count < 0 || count > 56 || address < 0 || address > 65535 || payload.Length > 56)
                throw new ArgumentException();
            byte[] frame = new byte[64];
            frame[0] = 0x55;
            frame[1] = (byte)cmd;
            frame[4] = (byte)(count ^ session);
            frame[5] = (byte)(address ^ session);
            frame[6] = (byte)((address >> 8) ^ session);
            frame[7] = (byte)(mode ^ session);
            for (int i = 0; i < payload.Length; i++)
                frame[8 + i] = (byte)(payload[i] ^ session);
            frame[3] = Sum(frame);
            var response = exchange(frame);
            if (response.Length != 64 || response[0] != 0xaa || response[1] != cmd || response[2] != 0 ||
                response[3] != Sum(response))
                throw Invalid(cmd);
            return response;
        }

        byte[] Request(int cmd, int offset, int count, byte[] source, int mode)
        {
            byte[] reply = Send(cmd, offset, count, source, mode);
            for (int i = 4; i < 64; i++)
                reply[i] ^= session;
            if (reply[4] != count || (reply[5] + 256 * reply[6]) != offset)
                throw Invalid(cmd);
            return reply.Skip(8).Take(count).ToArray();
        }

        public byte[] Read(int command, int offset, int length, int mode = 0)
        {
            switch (command)
            {
                case 0xa0:
                case 0xa1:
                case 0xb1:
                case 0xb2:
                case 0xd5:
                case 0xf3:
                    break;
                case 0xb5:
                case 0xb8:
                case 0xbb:
                case 0xc2:
                case 0xd1:
                case 0xd2:
                case 0xe1:
                    break;
                default:
                    throw new ArgumentException("不支持的读取指令");
            }
            if (command == 0xd5 && (length != 17 || offset != 0))
                throw new ArgumentException();
            return Request(command, offset, length, new byte[0], mode);
        }

        public void Write(int command, int offset, byte[] value, int mode = 0)
        {
            int n = value.Length;
            switch (command)
            {
                case 0xc3:
                    if (n <= 0 || n > 56 || offset < 0 || offset + n > 4096 ||
                        offset / 2048 != (offset + n - 1) / 2048 || n % 4 != 0 || offset % 4 != 0)
                        throw new ArgumentException();
                    break;
                case 0xb9:
                case 0xbc:
                case 0xb6:
                    if (n != (command == 0xb9   ? 8
                              : command == 0xbc ? 2
                                                : 4) ||
                        offset < 0 || offset % n != 0 || offset + n > 64 * n)
                        throw new ArgumentException();
                    break;
                case 0xe2:
                    if (offset != 0 || n != 4 || value[0] < 1 || value[0] > 3 || value.Skip(1).Any(x => x > 1))
                        throw new ArgumentException();
                    break;
                case 0xb3:
                    if (n != 2 || offset % 2 != 0 || offset < 0 || offset >= 1472)
                        throw new ArgumentException();
                    break;
                case 0xd6:
                    if (offset == 0 && n == 1 && value[0] > 0 && value[0] <= 21)
                        break;
                    if (!((offset == 0 && n == 9) || (offset == 9 && n == 8) ||
                          ((offset == 1 || offset == 10) && n == 1 && value[0] <= 100)))
                        throw new ArgumentException();
                    break;
                case 0xd8:
                    if (n == 0 || n % 4 != 0 || n > 56 || offset < 0 || offset % 4 != 0 || offset + n > 320)
                        throw new ArgumentException();
                    for (int i = 0; i < n; i += 4)
                        if (value[i] >= 80)
                            throw new ArgumentException();
                    break;
                case 0xf5:
                    if (n != 4 || offset != 0)
                        throw new ArgumentException();
                    break;
                default:
                    throw new ArgumentException("不支持的写入指令");
            }
            Request(command, offset, n, value, mode);
        }
    }
}
