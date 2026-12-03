using System.Drawing;
using System.Security.Principal;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace RayTracing;

public class Program
{
    public unsafe static void Main()
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);

        var options = WindowOptions.Default with
        {
            Title = "Thingmabob",
            Size = new Vector2D<int>(800, 600),
            VSync = true,
        };

        var window = Window.Create(options);

        window.Load += () =>
        {
            // gl setup

            var gl = window.CreateOpenGL();

            // fullscreen quad

            var vao = gl.GenVertexArray();
            gl.BindVertexArray(vao);


            float[] vertices =
            [
                 1.0f,  1.0f,  0.0f,
                 1.0f, -1.0f,  0.0f,
                -1.0f, -1.0f,  0.0f,
                -1.0f,  1.0f,  0.0f,
            ];

            var vbo = gl.GenBuffer();
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);

            fixed (float* buf = vertices)
            {
                gl.BufferData(
                    BufferTargetARB.ArrayBuffer, (nuint)(vertices.Length * sizeof(float)),
                    buf, BufferUsageARB.StaticDraw);
            }


            uint[] indices =
            [
                0u, 1u, 3u,
                1u, 2u, 3u
            ];

            var ebo = gl.GenBuffer();
            gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, ebo);

            fixed (uint* buf = indices)
            {
                gl.BufferData(
                    BufferTargetARB.ElementArrayBuffer, (nuint)(indices.Length * sizeof(uint)),
                    buf, BufferUsageARB.StaticDraw);
            }


            const uint positionLoc = 0;
            gl.EnableVertexAttribArray(positionLoc);
            gl.VertexAttribPointer(positionLoc, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), (void*)0);


            gl.BindVertexArray(0);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, 0);
            gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, 0);

            // texture

            var tex = gl.GenTexture();
            gl.ActiveTexture(TextureUnit.Texture0);
            gl.BindTexture(TextureTarget.Texture2D, tex);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);

            gl.TexImage2D(
                TextureTarget.Texture2D, 0, InternalFormat.Rgba32f, (uint)window.Size.X, (uint)window.Size.Y,
                0, PixelFormat.Rgba, PixelType.Float, null);

            gl.BindImageTexture(0, tex, 0, false, 0, BufferAccessARB.ReadWrite, InternalFormat.Rgba32f);

            // fullscreen shader

            var fullscreenVertexSource = File.ReadAllText("Shaders/Fullscreen.vert");

            var fullscreenVertexShader = gl.CreateShader(ShaderType.VertexShader);
            gl.ShaderSource(fullscreenVertexShader, fullscreenVertexSource);
            gl.CompileShader(fullscreenVertexShader);
            gl.GetShader(fullscreenVertexShader, ShaderParameterName.CompileStatus, out int vStatus);

            if (vStatus != 1)
                throw new Exception(
                    "Fullscreen vertex shader failed to compile: " + gl.GetShaderInfoLog(fullscreenVertexShader));


            var fullscreenFragmentSource = File.ReadAllText("Shaders/Fullscreen.frag");

            var fullscreenFragmentShader = gl.CreateShader(ShaderType.FragmentShader);
            gl.ShaderSource(fullscreenFragmentShader, fullscreenFragmentSource);
            gl.CompileShader(fullscreenFragmentShader);
            gl.GetShader(fullscreenFragmentShader, ShaderParameterName.CompileStatus, out int fStatus);

            if (fStatus != 1)
                throw new Exception(
                    "Fullscreen vertex shader failed to compile: " + gl.GetShaderInfoLog(fullscreenFragmentShader));


            var fullscreenProgram = gl.CreateProgram();
            gl.AttachShader(fullscreenProgram, fullscreenVertexShader);
            gl.AttachShader(fullscreenProgram, fullscreenFragmentShader);
            gl.LinkProgram(fullscreenProgram);

            gl.DetachShader(fullscreenProgram, fullscreenVertexShader);
            gl.DetachShader(fullscreenProgram, fullscreenFragmentShader);
            gl.DeleteShader(fullscreenVertexShader);
            gl.DeleteShader(fullscreenFragmentShader);

            // compute shader

            var computeShaderSource = File.ReadAllText("Shaders/RTX.comp");

            var computeShader = gl.CreateShader(ShaderType.ComputeShader);
            gl.ShaderSource(computeShader, computeShaderSource);
            gl.CompileShader(computeShader);
            gl.GetShader(computeShader, ShaderParameterName.CompileStatus, out int cStatus);

            if (cStatus != 1)
                throw new Exception(
                    "Compute shader failed to compile: " + gl.GetShaderInfoLog(computeShader));

            var computeProgram = gl.CreateProgram();
            gl.AttachShader(computeProgram, computeShader);
            gl.LinkProgram(computeProgram);

            gl.DetachShader(computeProgram, computeShader);
            gl.DeleteShader(computeShader);

            // execute compute shader

            gl.UseProgram(computeProgram);
            gl.ActiveTexture(TextureUnit.Texture0);
            gl.BindTexture(TextureTarget.Texture2D, tex);
            gl.DispatchCompute((uint)window.Size.X, (uint)window.Size.Y, 1);
            gl.MemoryBarrier(MemoryBarrierMask.ShaderImageAccessBarrierBit);

            window.Update += (_) =>
            {
                // render to screen

                gl.Viewport(0, 0, (uint)window.Size.X, (uint)window.Size.Y);
                gl.ClearColor(Color.Black);
                gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

                gl.BindVertexArray(vao);

                gl.UseProgram(fullscreenProgram);
                gl.ActiveTexture(TextureUnit.Texture0);
                gl.BindTexture(TextureTarget.Texture2D, tex);
                gl.Uniform1(2, 0);

                gl.DrawElements(PrimitiveType.Triangles, (uint)indices.Length, DrawElementsType.UnsignedInt, null);

                // window.SwapBuffers();
            };

            // cleaning up

            // gl.DeleteProgram(fullscreenProgram);
            // gl.DeleteProgram(computeProgram);

            // gl.DeleteTexture(tex);

            // gl.DeleteBuffer(vbo);
            // gl.DeleteBuffer(ebo);

            // gl.DeleteVertexArray(vao);
        };

        window.Run();
    }
}