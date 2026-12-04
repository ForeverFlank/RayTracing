using System.Drawing;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace RayTracing;

public class Program
{
    private static IWindow _window = null!;
    private static GL _gl = null!;
    private static uint _vao;
    private static uint _vbo;
    private static uint _ebo;
    private static uint _fullscreenProgram;
    private static uint _computeProgram;
    private static uint _texture;

    public static void Main()
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);

        var options = WindowOptions.Default with
        {
            Title = "Thingmabob",
            Size = new Vector2D<int>(800, 600),
            VSync = true,
        };

        _window = Window.Create(options);

        _window.Load += OnLoad;
        _window.Update += OnUpdate;

        _window.Run();
    }

    public unsafe static void OnLoad()
    {
        // gl setup

        _gl = _window.CreateOpenGL();

        // fullscreen quad

        _vao = _gl.GenVertexArray();
        _gl.BindVertexArray(_vao);


        float[] vertices =
        [
             1.0f,  1.0f,  0.0f,
             1.0f, -1.0f,  0.0f,
            -1.0f, -1.0f,  0.0f,
            -1.0f,  1.0f,  0.0f,
        ];

        _vbo = _gl.GenBuffer();
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);

        fixed (float* buf = vertices)
        {
            _gl.BufferData(
                BufferTargetARB.ArrayBuffer, (nuint)(vertices.Length * sizeof(float)),
                buf, BufferUsageARB.StaticDraw);
        }


        uint[] indices =
        [
            0u, 1u, 3u,
            1u, 2u, 3u
        ];

        _ebo = _gl.GenBuffer();
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ebo);

        fixed (uint* buf = indices)
        {
            _gl.BufferData(
                BufferTargetARB.ElementArrayBuffer, (nuint)(indices.Length * sizeof(uint)),
                buf, BufferUsageARB.StaticDraw);
        }


        const uint positionLoc = 0;
        _gl.EnableVertexAttribArray(positionLoc);
        _gl.VertexAttribPointer(positionLoc, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), (void*)0);


        _gl.BindVertexArray(0);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, 0);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, 0);

        // texture

        _texture = _gl.GenTexture();
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, _texture);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);

        _gl.TexImage2D(
            TextureTarget.Texture2D, 0, InternalFormat.Rgba32f, (uint)_window.Size.X, (uint)_window.Size.Y,
            0, PixelFormat.Rgba, PixelType.Float, null);

        _gl.BindImageTexture(0, _texture, 0, false, 0, BufferAccessARB.ReadWrite, InternalFormat.Rgba32f);

        // fullscreen shader

        var fullscreenVertexSource = File.ReadAllText("Shaders/Fullscreen.vert");

        var fullscreenVertexShader = _gl.CreateShader(ShaderType.VertexShader);
        _gl.ShaderSource(fullscreenVertexShader, fullscreenVertexSource);
        _gl.CompileShader(fullscreenVertexShader);
        _gl.GetShader(fullscreenVertexShader, ShaderParameterName.CompileStatus, out int vStatus);

        if (vStatus != 1)
            throw new Exception(
                "Fullscreen vertex shader failed to compile: " + _gl.GetShaderInfoLog(fullscreenVertexShader));


        var fullscreenFragmentSource = File.ReadAllText("Shaders/Fullscreen.frag");

        var fullscreenFragmentShader = _gl.CreateShader(ShaderType.FragmentShader);
        _gl.ShaderSource(fullscreenFragmentShader, fullscreenFragmentSource);
        _gl.CompileShader(fullscreenFragmentShader);
        _gl.GetShader(fullscreenFragmentShader, ShaderParameterName.CompileStatus, out int fStatus);

        if (fStatus != 1)
            throw new Exception(
                "Fullscreen vertex shader failed to compile: " + _gl.GetShaderInfoLog(fullscreenFragmentShader));


        _fullscreenProgram = _gl.CreateProgram();
        _gl.AttachShader(_fullscreenProgram, fullscreenVertexShader);
        _gl.AttachShader(_fullscreenProgram, fullscreenFragmentShader);
        _gl.LinkProgram(_fullscreenProgram);

        _gl.DetachShader(_fullscreenProgram, fullscreenVertexShader);
        _gl.DetachShader(_fullscreenProgram, fullscreenFragmentShader);
        _gl.DeleteShader(fullscreenVertexShader);
        _gl.DeleteShader(fullscreenFragmentShader);

        // compute shader

        var computeShaderSource = File.ReadAllText("Shaders/RTX.comp");

        var computeShader = _gl.CreateShader(ShaderType.ComputeShader);
        _gl.ShaderSource(computeShader, computeShaderSource);
        _gl.CompileShader(computeShader);
        _gl.GetShader(computeShader, ShaderParameterName.CompileStatus, out int cStatus);

        if (cStatus != 1)
            throw new Exception(
                "Compute shader failed to compile: " + _gl.GetShaderInfoLog(computeShader));

        _computeProgram = _gl.CreateProgram();
        _gl.AttachShader(_computeProgram, computeShader);
        _gl.LinkProgram(_computeProgram);

        _gl.DetachShader(_computeProgram, computeShader);
        _gl.DeleteShader(computeShader);

        // cleaning up

        // gl.DeleteProgram(_fullscreenProgram);
        // gl.DeleteProgram(computeProgram);

        // gl.DeleteTexture(_texture);

        // gl.DeleteBuffer(_vbo);
        // gl.DeleteBuffer(_ebo);

        // gl.DeleteVertexArray(_vao);

    }

    private static int _frameNumber = 0;

    public unsafe static void OnUpdate(double _)
    {
        // execute compute shader

        _gl.UseProgram(_computeProgram);

        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, _texture);

        var aspectRatioLoc = _gl.GetUniformLocation(_computeProgram, "uAspectRatio");
        var aspectRatio = (float)_window.Size.X / _window.Size.Y;
        _gl.Uniform1(aspectRatioLoc, aspectRatio);

        var frameNumberLoc = _gl.GetUniformLocation(_computeProgram, "uFrameNumber");
        _gl.Uniform1(frameNumberLoc, _frameNumber);

        _gl.DispatchCompute((uint)_window.Size.X, (uint)_window.Size.Y, 1);
        _gl.MemoryBarrier(MemoryBarrierMask.ShaderImageAccessBarrierBit);

        // render to screen

        _gl.Viewport(0, 0, (uint)_window.Size.X, (uint)_window.Size.Y);
        _gl.ClearColor(Color.Black);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        _gl.BindVertexArray(_vao);

        _gl.UseProgram(_fullscreenProgram);

        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, _texture);

        _gl.Uniform1(2, 0);

        _gl.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, null);

        // post-frame stuff

        // _window.SwapBuffers();

        _frameNumber += 1;
    }
}