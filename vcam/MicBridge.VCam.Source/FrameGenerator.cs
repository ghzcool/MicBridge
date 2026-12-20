namespace VCamNetSampleSourceAOT;

/// <summary>
/// MicBridge frame generator for the virtual camera media source.
/// Reads BGRA32 frames from the shared-memory section created by this DLL and converts them to NV12 on the CPU with
/// Media Foundation's Color Converter DSP (the same CPU path the original sample uses). The GPU/D3D path is
/// intentionally disabled (MediaStream.Set3DManager is a no-op), keeping the DLL small and deterministic.
/// When there is no fresh writer frame, a generated "no signal" placeholder (dark background, red border and the
/// texts "MicBridge Virtual Camera" / "Waiting for phone...") is emitted instead.
/// </summary>
public unsafe class FrameGenerator : IDisposable
{
    private bool _disposedValue;
    private uint _width;
    private uint _height;
    private ulong _frameCount;
    private SharedFrameReader? _reader;
    private IComObject<IMFTransform>? _converter;
    private byte[]? _bgra;
    private byte[]? _noSignal;

    public bool HasD3DManager => false;
    public ulong FrameCount => _frameCount;

    public long AcceptedFrames => _reader?.AcceptedFrames ?? 0;
    public long StaleHeartbeatCount => _reader?.StaleHeartbeatCount ?? 0;
    public long TornReadCount => _reader?.TornReadCount ?? 0;
    public long PublishedFrames { get; private set; }
    private long _lastObservedFrame;

    private static void SetConverterTypes(IMFTransform converter, uint width, uint height)
    {
        Functions.MFCreateMediaType(out var inputObj).ThrowOnError();
        using var inputType = new ComObject<IMFMediaType>(inputObj);
        inputType.Set(Constants.MF_MT_MAJOR_TYPE, Constants.MFMediaType_Video);
        inputType.Set(Constants.MF_MT_SUBTYPE, Constants.MFVideoFormat_RGB32);
        inputType.SetSize(Constants.MF_MT_FRAME_SIZE, width, height);
        inputType.Set(Constants.MF_MT_DEFAULT_STRIDE, width * 4);
        converter.SetInputType(0, inputType.Object, 0).ThrowOnError();

        Functions.MFCreateMediaType(out var outputObj).ThrowOnError();
        using var outputType = new ComObject<IMFMediaType>(outputObj);
        outputType.Set(Constants.MF_MT_MAJOR_TYPE, Constants.MFMediaType_Video);
        outputType.Set(Constants.MF_MT_SUBTYPE, Constants.MFVideoFormat_NV12);
        outputType.SetSize(Constants.MF_MT_FRAME_SIZE, width, height);
        outputType.Set(Constants.MF_MT_DEFAULT_STRIDE, width * 3 / 2);
        converter.SetOutputType(0, outputType.Object, 0).ThrowOnError();
    }

    public HRESULT SetD3DManager(nint manager, uint width, uint height)
    {
        // MicBridge forces the CPU path; see class comment.
        return Constants.S_OK;
    }

    public HRESULT EnsureRenderTarget(uint width, uint height)
    {
        try
        {
            _width = width;
            _height = height;
            _bgra = new byte[checked((int)(width * height * 4))];
            _noSignal = CreateNoSignalFrame(width, height);

            // The media source creates the section. Production uses Global\MicBridge.VCam.Frame;
            // MICBRIDGE_VCAM_SECTION is an override for tests (e.g. Local\...).
            var sectionName = Environment.GetEnvironmentVariable(SharedFrameLayout.SectionOverrideEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(sectionName))
                sectionName = SharedFrameLayout.DefaultSectionName;

            _reader?.Dispose();
            _reader = null;
            try
            {
                _reader = new SharedFrameReader(sectionName, width, height);
            }
            catch (Exception e)
            {
                // Keep streaming the no-signal placeholder even if the section cannot be created.
                ComHosting.Trace($"SharedFrameReader('{sectionName}') failed: {e}");
            }

            _converter?.Dispose();
            _converter = DirectN.Extensions.Com.ComObject.CoCreate<IMFTransform>(Constants.CLSID_CColorConvertDMO)
                ?? throw new InvalidOperationException("Cannot create Color Converter DSP.");
            SetConverterTypes(_converter.Object, width, height);
            _frameCount = 0;
            PublishedFrames = 0;
            _lastObservedFrame = 0;
            return Constants.S_OK;
        }
        catch (Exception e)
        {
            ComHosting.Trace(e.ToString());
            throw;
        }
    }

    // Minimal 5x7 bitmap glyphs for the placeholder texts (rows top to bottom, 5 bits per row, MSB = left).
    private static readonly Dictionary<char, byte[]> s_font = new()
    {
        ['M'] = [0b10001, 0b11011, 0b10101, 0b10101, 0b10001, 0b10001, 0b10001],
        ['i'] = [0b00100, 0b00000, 0b01100, 0b00100, 0b00100, 0b00100, 0b01110],
        ['c'] = [0b00000, 0b00000, 0b01110, 0b10000, 0b10000, 0b10001, 0b01110],
        ['B'] = [0b11110, 0b10001, 0b10001, 0b11110, 0b10001, 0b10001, 0b11110],
        ['r'] = [0b00000, 0b00000, 0b10110, 0b11001, 0b10000, 0b10000, 0b10000],
        ['d'] = [0b00001, 0b00001, 0b01111, 0b10001, 0b10001, 0b10001, 0b01111],
        ['g'] = [0b00000, 0b01111, 0b10001, 0b10001, 0b01111, 0b00001, 0b01110],
        ['e'] = [0b00000, 0b00000, 0b01110, 0b10001, 0b11111, 0b10000, 0b01110],
        ['V'] = [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100],
        ['t'] = [0b00100, 0b00100, 0b11111, 0b00100, 0b00100, 0b00101, 0b00010],
        ['u'] = [0b00000, 0b00000, 0b10001, 0b10001, 0b10001, 0b10011, 0b01101],
        ['a'] = [0b00000, 0b00000, 0b01110, 0b00001, 0b01111, 0b10001, 0b01111],
        ['l'] = [0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
        ['C'] = [0b01110, 0b10001, 0b10000, 0b10000, 0b10000, 0b10001, 0b01110],
        ['m'] = [0b00000, 0b00000, 0b11010, 0b10101, 0b10101, 0b10001, 0b10001],
        ['W'] = [0b10001, 0b10001, 0b10001, 0b10101, 0b10101, 0b11011, 0b10001],
        ['n'] = [0b00000, 0b00000, 0b10110, 0b11001, 0b10001, 0b10001, 0b10001],
        ['f'] = [0b00110, 0b01001, 0b01000, 0b11100, 0b01000, 0b01000, 0b01000],
        ['o'] = [0b00000, 0b00000, 0b01110, 0b10001, 0b10001, 0b10001, 0b01110],
        ['p'] = [0b00000, 0b11110, 0b10001, 0b10001, 0b11110, 0b10000, 0b10000],
        ['h'] = [0b10000, 0b10000, 0b10110, 0b11001, 0b10001, 0b10001, 0b10001],
        ['.'] = [0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b01100, 0b01100],
        [' '] = [0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b00000],
    };

    private static void DrawText(Span<byte> span, int width, int height, string text, int centerY, int scale, byte b, byte g, byte r)
    {
        const int glyphWidth = 5;
        const int glyphHeight = 7;
        var advance = (glyphWidth + 1) * scale;
        var textWidth = text.Length * advance - scale;
        var startX = (width - textWidth) / 2;
        var startY = centerY - glyphHeight * scale / 2;
        for (var ci = 0; ci < text.Length; ci++)
        {
            if (!s_font.TryGetValue(text[ci], out var glyph))
                continue;
            var glyphX = startX + ci * advance;
            for (var row = 0; row < glyphHeight; row++)
            {
                var bits = glyph[row];
                for (var col = 0; col < glyphWidth; col++)
                {
                    if ((bits & (1 << (glyphWidth - 1 - col))) == 0)
                        continue;
                    var px0 = glyphX + col * scale;
                    var py0 = startY + row * scale;
                    for (var dy = 0; dy < scale; dy++)
                    {
                        var y = py0 + dy;
                        if (y < 0 || y >= height)
                            continue;
                        var rowOffset = y * width * 4;
                        for (var dx = 0; dx < scale; dx++)
                        {
                            var x = px0 + dx;
                            if (x < 0 || x >= width)
                                continue;
                            var o = rowOffset + x * 4;
                            span[o] = b;
                            span[o + 1] = g;
                            span[o + 2] = r;
                            span[o + 3] = 255;
                        }
                    }
                }
            }
        }
    }

    private static byte[] CreateNoSignalFrame(uint width, uint height)
    {
        // BGRA32: charcoal background, red border, centered white texts.
        var bytes = new byte[checked((int)(width * height * 4))];
        var span = bytes.AsSpan();
        for (var i = 0; i < bytes.Length; i += 4)
        {
            span[i] = 40;      // B
            span[i + 1] = 42;  // G
            span[i + 2] = 46;  // R
            span[i + 3] = 255; // A
        }

        const int border = 8;
        for (var y = 0; y < height; y++)
        {
            var row = (int)(y * width * 4);
            for (var x = 0; x < width; x++)
            {
                if (x < border || y < border || x >= width - border || y >= height - border)
                {
                    var o = row + x * 4;
                    span[o] = 30;   // B
                    span[o + 1] = 30; // G
                    span[o + 2] = 220; // R
                    span[o + 3] = 255;
                }
            }
        }

        const int scale = 8;
        DrawText(span, (int)width, (int)height, "MicBridge Virtual Camera", (int)(height / 2) - 55, scale, 235, 235, 235);
        DrawText(span, (int)width, (int)height, "Waiting for phone...", (int)(height / 2) + 55, scale, 200, 205, 210);

        return bytes;
    }

    public IComObject<IMFSample> Generate(IComObject<IMFSample> sample, Guid format)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(sample);
            if (_bgra == null || _noSignal == null || _converter == null)
                throw new InvalidOperationException("EnsureRenderTarget must be called first.");

            long frameTimestampMs = 0;
            var heartbeatAgeMs = int.MaxValue;
            var gotFrame = false;
            if (_reader != null)
                gotFrame = _reader.TryRead(_bgra, out frameTimestampMs, out heartbeatAgeMs);
            if (!gotFrame)
            {
                _noSignal.CopyTo(_bgra, 0);
                ComHosting.Trace($"no signal; stale={_reader?.StaleHeartbeatCount} torn={_reader?.TornReadCount} age={heartbeatAgeMs}");
            }
            else
            {
                PublishedFrames++;
                _lastObservedFrame = frameTimestampMs;
            }

            IComObject<IMFSample> outSample;
            if (format == Constants.MFVideoFormat_NV12)
            {
                // Wrap the BGRA frame in a temporary memory sample for the Color Converter DSP.
                Functions.MFCreateSample(out var rgbSampleObj).ThrowOnError();
                using var rgbSample = new ComObject<IMFSample>(rgbSampleObj);
                Functions.MFCreateMemoryBuffer((uint)_bgra.Length, out var rgbBufferObj).ThrowOnError();
                using var rgbBuffer = new ComObject<IMFMediaBuffer>(rgbBufferObj);
                rgbSample.Object.AddBuffer(rgbBuffer.Object).ThrowOnError();
                rgbBuffer.WithLock((scanline, length, _) =>
                {
                    Marshal.Copy(_bgra, 0, scanline, _bgra.Length);
                });
                rgbBuffer.Object.SetCurrentLength((uint)_bgra.Length).ThrowOnError();

                _converter.Object.ProcessInput(0, rgbSample.Object, 0).ThrowOnError();

                DirectN.Extensions.Com.ComObject.WithComInstance(sample, outSamplePtr =>
                {
                    var buffers = new MFT_OUTPUT_DATA_BUFFER[1];
                    buffers[0].pSample = outSamplePtr;
                    _converter.Object.ProcessOutput(0, 1, buffers, out var status).ThrowOnError();
                    // The MFT writes into the supplied sample; the sample reference stays owned by the caller.
                });
                outSample = sample;
            }
            else
            {
                using var buffer = sample.GetBufferByIndex(0);
                buffer.WithLock((scanline, length, _) =>
                {
                    if (length < _bgra.Length)
                        throw new InvalidOperationException($"Sample buffer too small: {length} < {_bgra.Length}");
                    Marshal.Copy(_bgra, 0, scanline, _bgra.Length);
                });
                buffer.Object.SetCurrentLength((uint)_bgra.Length).ThrowOnError();
                outSample = sample;
            }

            _frameCount++;
            return outSample;
        }
        catch (Exception e)
        {
            ComHosting.Trace(e.ToString());
            throw;
        }
    }

    protected virtual void Dispose(bool disposing)
    {
        ComHosting.Trace();
        try
        {
            if (!_disposedValue)
            {
                if (disposing)
                {
                    _reader?.Dispose();
                    _reader = null;
                    _converter?.Dispose();
                    _converter = null;
                }

                _disposedValue = true;
            }
        }
        catch (Exception e)
        {
            ComHosting.Trace(e.ToString());
            throw;
        }
    }

    ~FrameGenerator()
    {
        Dispose(disposing: false);
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}
