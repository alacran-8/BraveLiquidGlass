using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// Yonlendirme yuzeyi olmayan, tiklamalari geciren pencere
class GpuPencere : Form {
    public GpuPencere() {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(1, 1);
    }
    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }
    protected override CreateParams CreateParams {
        get {
            var p = base.CreateParams;
            p.ExStyle |= 0x200000 | 0x80000 | 0x20 | 0x80 | 0x8000000; // NOREDIRECTIONBITMAP, LAYERED, TRANSPARENT, TOOLWINDOW, NOACTIVATE
            return p;
        }
    }
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        SetLayeredWindowAttributes(Handle, 0, 255, 2);
    }
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint renk, byte alfa, uint bayrak);
}

// Ortak D3D11 + DirectComposition aygiti ve tam ekran kose golgelendiricisi
class GpuAygit : IDisposable {
    internal static readonly Guid IID_IDXGIDevice = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
    internal static readonly Guid IID_IDXGIFactory2 = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0");
    internal static readonly Guid IID_ID3D11Texture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
    internal static readonly Guid IID_IDCompositionDevice = new Guid("c37ea93a-e7aa-450d-b16f-9746cb0407f3");

    internal IntPtr Dev, Ctx, Fabrika, DComp, Vs;
    bool birakildi;

    // Bir kez olusturulup saklanan COM vtable delegate'leri
    internal DCreateBuffer FnCreateBuffer;
    internal DCreateTexture2D FnCreateTexture2D;
    internal DCreateSRV FnCreateSRV;
    internal DCreateRTV FnCreateRTV;
    internal DCreateVS FnCreateVS;
    internal DCreatePS FnCreatePS;

    internal DPSSetSRV FnPSSetSRV;
    internal DPSSetShader FnPSSetShader;
    internal DVSSetShader FnVSSetShader;
    internal DDraw FnDraw;
    internal DMap FnMap;
    internal DUnmap FnUnmap;
    internal DPSSetCB FnPSSetCB;
    internal DIASetInputLayout FnIASetInputLayout;
    internal DIASetTopology FnIASetTopology;
    internal DOMSetRTV FnOMSetRTV;
    internal DOMSetBlend FnOMSetBlend;
    internal DRSSetViewports FnRSSetViewports;
    internal DCopyResource FnCopyResource;
    internal DUpdateSubresource FnUpdateSubresource;

    internal DCreateSwapChainForComp FnCreateSwapChain;
    internal DCompCommit FnDCompCommit;
    internal DCompCreateTarget FnDCompCreateTarget;
    internal DCompCreateVisual FnDCompCreateVisual;

    const string KOSE_HLSL =
        "float4 main(uint id : SV_VertexID) : SV_Position {\n" +
        "    float2 p = float2((id & 1) ? 3.0 : -1.0, (id & 2) ? -3.0 : 1.0);\n" +
        "    return float4(p, 0.0, 1.0);\n" +
        "}\n";

    public GpuAygit() {
        IntPtr dxgiDev = IntPtr.Zero, adapter = IntPtr.Zero;
        try {
            uint[] fls = { 0xb000, 0xa000 }; // FL 11_0, 10_0
            uint secilenFl;
            uint bayrak = 0x20 | 0x1 | 0x8; // BGRA_SUPPORT | SINGLETHREADED | PREVENT_INTERNAL_THREADING_OPTIMIZATIONS
            int hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, bayrak, fls, (uint)fls.Length, 7, out Dev, out secilenFl, out Ctx);
            if (hr < 0 || Dev == IntPtr.Zero || Ctx == IntPtr.Zero)
                throw new InvalidOperationException("D3D11CreateDevice basarisiz: 0x" + hr.ToString("X8"));

            // ID3D11Device vtable (d3d11.h)
            FnCreateBuffer = Vtbl<DCreateBuffer>(Dev, 3);
            FnCreateTexture2D = Vtbl<DCreateTexture2D>(Dev, 5);
            FnCreateSRV = Vtbl<DCreateSRV>(Dev, 7);
            FnCreateRTV = Vtbl<DCreateRTV>(Dev, 9);
            FnCreateVS = Vtbl<DCreateVS>(Dev, 12);
            FnCreatePS = Vtbl<DCreatePS>(Dev, 15);

            // ID3D11DeviceContext vtable (d3d11.h)
            FnPSSetSRV = Vtbl<DPSSetSRV>(Ctx, 8);
            FnPSSetShader = Vtbl<DPSSetShader>(Ctx, 9);
            FnVSSetShader = Vtbl<DVSSetShader>(Ctx, 11);
            FnDraw = Vtbl<DDraw>(Ctx, 13);
            FnMap = Vtbl<DMap>(Ctx, 14);
            FnUnmap = Vtbl<DUnmap>(Ctx, 15);
            FnPSSetCB = Vtbl<DPSSetCB>(Ctx, 16);
            FnIASetInputLayout = Vtbl<DIASetInputLayout>(Ctx, 17);
            FnIASetTopology = Vtbl<DIASetTopology>(Ctx, 24);
            FnOMSetRTV = Vtbl<DOMSetRTV>(Ctx, 33);
            FnOMSetBlend = Vtbl<DOMSetBlend>(Ctx, 35);
            FnRSSetViewports = Vtbl<DRSSetViewports>(Ctx, 44);
            FnCopyResource = Vtbl<DCopyResource>(Ctx, 47);
            FnUpdateSubresource = Vtbl<DUpdateSubresource>(Ctx, 48);

            // IDXGIDevice -> IDXGIAdapter -> IDXGIFactory2
            Guid gDxgi = IID_IDXGIDevice;
            hr = Vtbl<DQueryInterface>(Dev, 0)(Dev, ref gDxgi, out dxgiDev);
            if (hr < 0) throw new InvalidOperationException("IDXGIDevice alinamadi: 0x" + hr.ToString("X8"));

            hr = Vtbl<DGetAdapter>(dxgiDev, 7)(dxgiDev, out adapter);
            if (hr < 0) throw new InvalidOperationException("IDXGIAdapter alinamadi: 0x" + hr.ToString("X8"));

            Guid gFac = IID_IDXGIFactory2;
            hr = Vtbl<DGetParent>(adapter, 6)(adapter, ref gFac, out Fabrika);
            if (hr < 0) throw new InvalidOperationException("IDXGIFactory2 alinamadi: 0x" + hr.ToString("X8"));
            FnCreateSwapChain = Vtbl<DCreateSwapChainForComp>(Fabrika, 24); // dxgi1_2.h

            // DirectComposition aygiti (dcomp.h)
            Guid gDComp = IID_IDCompositionDevice;
            hr = DCompositionCreateDevice(dxgiDev, ref gDComp, out DComp);
            if (hr < 0 || DComp == IntPtr.Zero) throw new InvalidOperationException("DCompositionCreateDevice basarisiz: 0x" + hr.ToString("X8"));
            FnDCompCommit = Vtbl<DCompCommit>(DComp, 3);
            FnDCompCreateTarget = Vtbl<DCompCreateTarget>(DComp, 6);
            FnDCompCreateVisual = Vtbl<DCompCreateVisual>(DComp, 7);

            // Ortak tam ekran kose golgelendiricisi
            byte[] vsKod = Derle(KOSE_HLSL, "vs_4_0");
            unsafe {
                fixed (byte* p = vsKod) {
                    hr = FnCreateVS(Dev, (IntPtr)p, (IntPtr)vsKod.Length, IntPtr.Zero, out Vs);
                }
            }
            if (hr < 0) throw new InvalidOperationException("CreateVertexShader basarisiz: 0x" + hr.ToString("X8"));
        } catch {
            Dispose();
            throw;
        } finally {
            Birak(ref adapter);
            Birak(ref dxgiDev);
        }
    }

    // HLSL kodunu d3dcompiler_47.dll ile derler, bitince DLL'i birakir
    internal static byte[] Derle(string hlsl, string profil) {
        IntPtr lib = LoadLibrary("d3dcompiler_47.dll");
        if (lib == IntPtr.Zero) throw new InvalidOperationException("d3dcompiler_47.dll yuklenemedi");
        IntPtr kodBlob = IntPtr.Zero, hataBlob = IntPtr.Zero;
        try {
            IntPtr fnPtr = GetProcAddress(lib, "D3DCompile");
            if (fnPtr == IntPtr.Zero) throw new InvalidOperationException("D3DCompile bulunamadi");
            var fn = (DD3DCompile)Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(DD3DCompile));
            byte[] src = Encoding.ASCII.GetBytes(hlsl);
            int hr;
            unsafe {
                fixed (byte* p = src) {
                    hr = fn((IntPtr)p, (IntPtr)src.Length, null, IntPtr.Zero, IntPtr.Zero, "main", profil, 1u << 15, 0, out kodBlob, out hataBlob);
                }
            }
            if (hr < 0 || kodBlob == IntPtr.Zero) {
                string msg = "HLSL derleme hatasi: 0x" + hr.ToString("X8");
                if (hataBlob != IntPtr.Zero) {
                    IntPtr hp = Vtbl<DBlobPtr>(hataBlob, 3)(hataBlob);
                    int hl = (int)Vtbl<DBlobSize>(hataBlob, 4)(hataBlob);
                    if (hp != IntPtr.Zero && hl > 0) msg += "\n" + Marshal.PtrToStringAnsi(hp, hl);
                }
                throw new InvalidOperationException(msg);
            }
            IntPtr kp = Vtbl<DBlobPtr>(kodBlob, 3)(kodBlob);
            int kl = (int)Vtbl<DBlobSize>(kodBlob, 4)(kodBlob);
            var sonuc = new byte[kl];
            Marshal.Copy(kp, sonuc, 0, kl);
            return sonuc;
        } finally {
            Birak(ref kodBlob);
            Birak(ref hataBlob);
            FreeLibrary(lib);
        }
    }

    internal static T Vtbl<T>(IntPtr nesne, int sira) where T : class {
        IntPtr vtbl = Marshal.ReadIntPtr(nesne);
        IntPtr fn = Marshal.ReadIntPtr(vtbl, sira * IntPtr.Size);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
    }

    internal static void Birak(ref IntPtr p) {
        if (p != IntPtr.Zero) {
            Vtbl<DRelease>(p, 2)(p);
            p = IntPtr.Zero;
        }
    }

    public void Dispose() {
        if (birakildi) return;
        birakildi = true;
        Birak(ref Vs);
        Birak(ref DComp);
        Birak(ref Fabrika);
        Birak(ref Ctx);
        Birak(ref Dev);
    }

    // Struct tanimlari
    [StructLayout(LayoutKind.Sequential)] internal struct D3D11_BUFFER_DESC { public uint ByteWidth, Usage, BindFlags, CPUAccessFlags, MiscFlags, StructureByteStride; }
    [StructLayout(LayoutKind.Sequential)] internal struct D3D11_TEXTURE2D_DESC { public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CPUAccessFlags, MiscFlags; }
    [StructLayout(LayoutKind.Sequential)] internal struct D3D11_SUBRESOURCE_DATA { public IntPtr pSysMem; public uint SysMemPitch, SysMemSlicePitch; }
    [StructLayout(LayoutKind.Sequential)] internal struct D3D11_MAPPED_SUBRESOURCE { public IntPtr pData; public uint RowPitch, DepthPitch; }
    [StructLayout(LayoutKind.Sequential)] internal struct D3D11_VIEWPORT { public float TopLeftX, TopLeftY, Width, Height, MinDepth, MaxDepth; }
    [StructLayout(LayoutKind.Sequential)] internal struct DXGI_SWAP_CHAIN_DESC1 {
        public uint Width, Height, Format;
        public int Stereo;
        public uint SampleCount, SampleQuality, BufferUsage, BufferCount, Scaling, SwapEffect, AlphaMode, Flags;
    }

    // COM delegate turleri
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DQueryInterface(IntPtr p, ref Guid iid, out IntPtr obj);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate uint DRelease(IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate IntPtr DBlobPtr(IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate IntPtr DBlobSize(IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCreateBuffer(IntPtr dev, ref D3D11_BUFFER_DESC desc, IntPtr init, out IntPtr buf);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCreateTexture2D(IntPtr dev, ref D3D11_TEXTURE2D_DESC desc, IntPtr init, out IntPtr tex);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCreateSRV(IntPtr dev, IntPtr res, IntPtr desc, out IntPtr srv);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCreateRTV(IntPtr dev, IntPtr res, IntPtr desc, out IntPtr rtv);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCreateVS(IntPtr dev, IntPtr bc, IntPtr len, IntPtr link, out IntPtr vs);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCreatePS(IntPtr dev, IntPtr bc, IntPtr len, IntPtr link, out IntPtr ps);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DPSSetSRV(IntPtr ctx, uint slot, uint n, IntPtr srvs);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DPSSetShader(IntPtr ctx, IntPtr ps, IntPtr ci, uint n);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DVSSetShader(IntPtr ctx, IntPtr vs, IntPtr ci, uint n);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DDraw(IntPtr ctx, uint vCount, uint start);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DMap(IntPtr ctx, IntPtr res, uint sub, uint type, uint flags, out D3D11_MAPPED_SUBRESOURCE mapped);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DUnmap(IntPtr ctx, IntPtr res, uint sub);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DPSSetCB(IntPtr ctx, uint slot, uint n, IntPtr cbs);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DIASetInputLayout(IntPtr ctx, IntPtr il);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DIASetTopology(IntPtr ctx, uint topo);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DOMSetRTV(IntPtr ctx, uint n, IntPtr rtvs, IntPtr dsv);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DOMSetBlend(IntPtr ctx, IntPtr bs, IntPtr factor, uint mask);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DRSSetViewports(IntPtr ctx, uint n, ref D3D11_VIEWPORT vp);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DCopyResource(IntPtr ctx, IntPtr dst, IntPtr src);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void DUpdateSubresource(IntPtr ctx, IntPtr dst, uint sub, IntPtr box, IntPtr src, uint rowPitch, uint depthPitch);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DGetAdapter(IntPtr dev, out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DGetParent(IntPtr obj, ref Guid iid, out IntPtr parent);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCreateSwapChainForComp(IntPtr fac, IntPtr dev, ref DXGI_SWAP_CHAIN_DESC1 desc, IntPtr outp, out IntPtr sc);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DPresent(IntPtr sc, uint sync, uint flags);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DGetBuffer(IntPtr sc, uint idx, ref Guid iid, out IntPtr surf);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DResizeBuffers(IntPtr sc, uint count, uint w, uint h, uint fmt, uint flags);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCompCommit(IntPtr dc);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCompCreateTarget(IntPtr dc, IntPtr hwnd, int topmost, out IntPtr target);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCompCreateVisual(IntPtr dc, out IntPtr visual);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCompSetRoot(IntPtr target, IntPtr visual);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int DCompSetContent(IntPtr visual, IntPtr content);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DD3DCompile(
        IntPtr src, IntPtr len, [MarshalAs(UnmanagedType.LPStr)] string name, IntPtr defines, IntPtr include,
        [MarshalAs(UnmanagedType.LPStr)] string entry, [MarshalAs(UnmanagedType.LPStr)] string target,
        uint flags1, uint flags2, out IntPtr code, out IntPtr err);

    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(
        IntPtr adapter, uint driverType, IntPtr sw, uint flags, uint[] fls, uint flCount, uint sdkVer,
        out IntPtr dev, out uint fl, out IntPtr ctx);
    [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice(IntPtr dxgiDev, ref Guid iid, out IntPtr dcomp);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string ad);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr lib, string ad);
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr lib);
}

// Tek pencere icin swapchain, sabit tampon, dokular ve piksel golgelendirici
class GpuYuzey : IDisposable {
    readonly GpuAygit a;
    IntPtr ps, cbuf, hedef, gorsel, sc, rtv, staging;
    readonly IntPtr[] dokular = new IntPtr[2];
    readonly IntPtr[] srvler = new IntPtr[2];
    readonly float[] sabitTampon;
    readonly int cbufBayt;
    int gen, yuk;
    bool birakildi;

    // Bir kez olusturulup saklanan swapchain ve dcomp delegate'leri
    GpuAygit.DCompSetRoot fnSetRoot;
    GpuAygit.DCompSetContent fnSetContent;
    GpuAygit.DPresent fnPresent;
    GpuAygit.DGetBuffer fnGetBuffer;
    GpuAygit.DResizeBuffers fnResizeBuffers;

    public GpuYuzey(GpuAygit aygit, IntPtr hwnd, string pikselHlsl, int sabitBayt) {
        if (aygit == null) throw new InvalidOperationException("GpuAygit bos");
        if (hwnd == IntPtr.Zero) throw new InvalidOperationException("Pencere handle bos");
        a = aygit;
        cbufBayt = ((Math.Max(sabitBayt, 16) + 15) / 16) * 16;
        sabitTampon = new float[cbufBayt / 4];

        try {
            byte[] psKod = GpuAygit.Derle(pikselHlsl, "ps_4_0");
            int hr;
            unsafe {
                fixed (byte* p = psKod) {
                    hr = a.FnCreatePS(a.Dev, (IntPtr)p, (IntPtr)psKod.Length, IntPtr.Zero, out ps);
                }
            }
            if (hr < 0) throw new InvalidOperationException("CreatePixelShader basarisiz: 0x" + hr.ToString("X8"));

            var bdesc = new GpuAygit.D3D11_BUFFER_DESC { ByteWidth = (uint)cbufBayt, Usage = 0, BindFlags = 4 };
            hr = a.FnCreateBuffer(a.Dev, ref bdesc, IntPtr.Zero, out cbuf);
            if (hr < 0) throw new InvalidOperationException("CreateBuffer basarisiz: 0x" + hr.ToString("X8"));

            hr = a.FnDCompCreateTarget(a.DComp, hwnd, 1, out hedef);
            if (hr < 0) throw new InvalidOperationException("CreateTargetForHwnd basarisiz: 0x" + hr.ToString("X8"));
            hr = a.FnDCompCreateVisual(a.DComp, out gorsel);
            if (hr < 0) throw new InvalidOperationException("CreateVisual basarisiz: 0x" + hr.ToString("X8"));

            fnSetRoot = GpuAygit.Vtbl<GpuAygit.DCompSetRoot>(hedef, 3); // dcomp.h
            fnSetContent = GpuAygit.Vtbl<GpuAygit.DCompSetContent>(gorsel, 15); // dcomp.h
            hr = fnSetRoot(hedef, gorsel);
            if (hr < 0) throw new InvalidOperationException("SetRoot basarisiz: 0x" + hr.ToString("X8"));
        } catch {
            Dispose();
            throw;
        }
    }

    public bool Boyutla(int w, int h) {
        if (birakildi || w < 1 || h < 1) return false;
        if (sc != IntPtr.Zero && rtv != IntPtr.Zero && gen == w && yuk == h) return true;

        int hr;
        if (sc == IntPtr.Zero) {
            var desc = new GpuAygit.DXGI_SWAP_CHAIN_DESC1 {
                Width = (uint)w,
                Height = (uint)h,
                Format = 87, // DXGI_FORMAT_B8G8R8A8_UNORM
                Stereo = 0,
                SampleCount = 1,
                SampleQuality = 0,
                BufferUsage = 0x20, // DXGI_USAGE_RENDER_TARGET_OUTPUT
                BufferCount = 2,
                Scaling = 0, // DXGI_SCALING_STRETCH
                SwapEffect = 3, // DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL
                AlphaMode = 1, // DXGI_ALPHA_MODE_PREMULTIPLIED
                Flags = 0
            };
            hr = a.FnCreateSwapChain(a.Fabrika, a.Dev, ref desc, IntPtr.Zero, out sc);
            if (hr < 0 || sc == IntPtr.Zero) return false;

            fnPresent = GpuAygit.Vtbl<GpuAygit.DPresent>(sc, 8);
            fnGetBuffer = GpuAygit.Vtbl<GpuAygit.DGetBuffer>(sc, 9);
            fnResizeBuffers = GpuAygit.Vtbl<GpuAygit.DResizeBuffers>(sc, 13);

            hr = fnSetContent(gorsel, sc);
            if (hr < 0) return false;
            hr = a.FnDCompCommit(a.DComp);
            if (hr < 0) return false;
        } else {
            a.FnOMSetRTV(a.Ctx, 0, IntPtr.Zero, IntPtr.Zero);
            GpuAygit.Birak(ref rtv);
            GpuAygit.Birak(ref staging);
            hr = fnResizeBuffers(sc, 2, (uint)w, (uint)h, 87, 0);
            if (hr < 0) return false;
        }

        IntPtr bb = IntPtr.Zero;
        Guid gTex = GpuAygit.IID_ID3D11Texture2D;
        hr = fnGetBuffer(sc, 0, ref gTex, out bb);
        if (hr < 0 || bb == IntPtr.Zero) return false;
        hr = a.FnCreateRTV(a.Dev, bb, IntPtr.Zero, out rtv);
        GpuAygit.Birak(ref bb);
        if (hr < 0 || rtv == IntPtr.Zero) return false;

        gen = w;
        yuk = h;
        return true;
    }

    public unsafe bool Doku(int yuva, int w, int h, float[] rgba) {
        if (birakildi || yuva < 0 || yuva >= dokular.Length || w < 1 || h < 1 || rgba == null || rgba.Length < w * h * 4)
            return false;

        var desc = new GpuAygit.D3D11_TEXTURE2D_DESC {
            Width = (uint)w,
            Height = (uint)h,
            MipLevels = 1,
            ArraySize = 1,
            Format = 2, // DXGI_FORMAT_R32G32B32A32_FLOAT
            SampleCount = 1,
            SampleQuality = 0,
            Usage = 1, // D3D11_USAGE_IMMUTABLE
            BindFlags = 8, // D3D11_BIND_SHADER_RESOURCE
            CPUAccessFlags = 0,
            MiscFlags = 0
        };

        IntPtr yeniTex = IntPtr.Zero, yeniSrv = IntPtr.Zero;
        int hr;
        fixed (float* p = rgba) {
            var init = new GpuAygit.D3D11_SUBRESOURCE_DATA { pSysMem = (IntPtr)p, SysMemPitch = (uint)(w * 16), SysMemSlicePitch = 0 };
            hr = a.FnCreateTexture2D(a.Dev, ref desc, (IntPtr)(&init), out yeniTex);
        }
        if (hr < 0 || yeniTex == IntPtr.Zero) return false;

        hr = a.FnCreateSRV(a.Dev, yeniTex, IntPtr.Zero, out yeniSrv);
        if (hr < 0 || yeniSrv == IntPtr.Zero) {
            GpuAygit.Birak(ref yeniTex);
            return false;
        }

        GpuAygit.Birak(ref srvler[yuva]);
        GpuAygit.Birak(ref dokular[yuva]);
        dokular[yuva] = yeniTex;
        srvler[yuva] = yeniSrv;
        return true;
    }

    unsafe void CizKomut() {
        IntPtr r = rtv;
        IntPtr cb = cbuf;
        var vp = new GpuAygit.D3D11_VIEWPORT { TopLeftX = 0, TopLeftY = 0, Width = gen, Height = yuk, MinDepth = 0, MaxDepth = 1 };
        a.FnOMSetRTV(a.Ctx, 1, (IntPtr)(&r), IntPtr.Zero);
        a.FnOMSetBlend(a.Ctx, IntPtr.Zero, IntPtr.Zero, 0xFFFFFFFF);
        a.FnRSSetViewports(a.Ctx, 1, ref vp);
        a.FnIASetInputLayout(a.Ctx, IntPtr.Zero);
        a.FnIASetTopology(a.Ctx, 4); // TRIANGLELIST
        a.FnVSSetShader(a.Ctx, a.Vs, IntPtr.Zero, 0);
        a.FnPSSetShader(a.Ctx, ps, IntPtr.Zero, 0);
        a.FnPSSetCB(a.Ctx, 0, 1, (IntPtr)(&cb));
        fixed (IntPtr* s = srvler) {
            a.FnPSSetSRV(a.Ctx, 0, 2, (IntPtr)s);
        }
        a.FnDraw(a.Ctx, 3, 0);
    }

    public unsafe bool Ciz(float[] sabitler) {
        if (birakildi || sc == IntPtr.Zero || rtv == IntPtr.Zero || sabitler == null) return false;
        if (sabitler.Length * 4 >= cbufBayt) {
            fixed (float* p = sabitler) {
                a.FnUpdateSubresource(a.Ctx, cbuf, 0, IntPtr.Zero, (IntPtr)p, 0, 0);
            }
        } else {
            Array.Clear(sabitTampon, 0, sabitTampon.Length);
            Array.Copy(sabitler, sabitTampon, sabitler.Length);
            fixed (float* p = sabitTampon) {
                a.FnUpdateSubresource(a.Ctx, cbuf, 0, IntPtr.Zero, (IntPtr)p, 0, 0);
            }
        }
        CizKomut();
        int hr = fnPresent(sc, 0, 0);
        return hr >= 0;
    }

    // Deneme icin son sabitlerle arka tampona cizip BGRA baytlarini okur
    internal byte[] Oku() {
        if (birakildi || sc == IntPtr.Zero || rtv == IntPtr.Zero || gen < 1 || yuk < 1) return null;
        if (staging == IntPtr.Zero) {
            var desc = new GpuAygit.D3D11_TEXTURE2D_DESC {
                Width = (uint)gen,
                Height = (uint)yuk,
                MipLevels = 1,
                ArraySize = 1,
                Format = 87,
                SampleCount = 1,
                SampleQuality = 0,
                Usage = 3, // D3D11_USAGE_STAGING
                BindFlags = 0,
                CPUAccessFlags = 0x20000, // D3D11_CPU_ACCESS_READ
                MiscFlags = 0
            };
            if (a.FnCreateTexture2D(a.Dev, ref desc, IntPtr.Zero, out staging) < 0) return null;
        }

        // FLIP_SEQUENTIAL Present sonrasi buffer 0 doner; mevcut sabitlerle tekrar cizip kopyala
        CizKomut();

        IntPtr bb = IntPtr.Zero;
        Guid gTex = GpuAygit.IID_ID3D11Texture2D;
        if (fnGetBuffer(sc, 0, ref gTex, out bb) < 0 || bb == IntPtr.Zero) return null;
        a.FnCopyResource(a.Ctx, staging, bb);
        GpuAygit.Birak(ref bb);

        GpuAygit.D3D11_MAPPED_SUBRESOURCE map;
        if (a.FnMap(a.Ctx, staging, 0, 1, 0, out map) < 0) return null; // D3D11_MAP_READ = 1
        var veri = new byte[gen * yuk * 4];
        try {
            int satirBayt = gen * 4;
            for (int y = 0; y < yuk; y++) {
                Marshal.Copy(IntPtr.Add(map.pData, y * (int)map.RowPitch), veri, y * satirBayt, satirBayt);
            }
        } finally {
            a.FnUnmap(a.Ctx, staging, 0);
        }
        return veri;
    }

    public void Dispose() {
        if (birakildi) return;
        birakildi = true;
        GpuAygit.Birak(ref staging);
        GpuAygit.Birak(ref rtv);
        GpuAygit.Birak(ref sc);
        GpuAygit.Birak(ref gorsel);
        GpuAygit.Birak(ref hedef);
        for (int i = 0; i < dokular.Length; i++) {
            GpuAygit.Birak(ref srvler[i]);
            GpuAygit.Birak(ref dokular[i]);
        }
        GpuAygit.Birak(ref cbuf);
        GpuAygit.Birak(ref ps);
    }
}

static class GpuHlsl {
    public const string Sekme = @"
cbuffer SekmeSabit : register(b0) {
    float4 c0;  // X, Y, W, H
    float4 c1;  // A.X, A.Y, A.W, A.H
    float4 c2;  // B.X, B.Y, B.W, B.H
    float4 c3;  // yer.X, yer.Y, yer.W, yer.H
    float4 c4;  // A.R, B.R, yer.R, o
    float4 c5;  // g, iki, otur, zeminVar
    float4 c6;  // isikX, isikY, fg, guc
    float4 c7;  // ses, pay, kay, kenar
    float4 c8;  // kalin, 0, 0, 0
    float4 c9;  // renk0, renk1, renk2, 0
    float4 c10; // renk3, renk4, renk5, 0
    float4 c11; // zemin[0] rgb/255, 0
};

float Uzaklik(float2 p, float4 k, float r, out float2 n) {
    float px = p.x - k.x;
    float py = p.y - k.y;
    float sx = px < 0.0 ? -1.0 : 1.0;
    float sy = py < 0.0 ? -1.0 : 1.0;
    float qx = px * sx - k.z + r;
    float qy = py * sy - k.w + r;
    float ox = max(qx, 0.0);
    float oy = max(qy, 0.0);
    float len = sqrt(ox * ox + oy * oy);
    n = float2(0.0, 0.0);
    if (len > 0.0) {
        n = float2(sx * ox / len, sy * oy / len);
    } else if (qx > qy) {
        n.x = sx;
    } else {
        n.y = sy;
    }
    return len + min(max(qx, qy), 0.0) - r;
}

float Tasan(float4 k, float r, float2 p, float o, float tas) {
    if (abs(p.x - k.x) > k.z + tas || abs(p.y - k.y) > k.w + tas) return 0.0;
    float2 tmp;
    float hap = saturate(0.5 - Uzaklik(p, k, r, tmp));
    if (hap >= 1.0) return 0.0;
    float r2 = min(8.0 * o, r);
    return (1.0 - hap) * saturate(tas - Uzaklik(p, k, r2, tmp));
}

float4 main(float4 pos : SV_Position) : SV_Target {
    if (pos.x >= c0.z || pos.y >= c0.w) return float4(0.0, 0.0, 0.0, 0.0);

    int xi = (int)pos.x;
    int yi = (int)pos.y;
    float gx = c0.x + (float)xi + 0.5;
    float gy = c0.y + (float)yi + 0.5;
    float2 gp = float2(gx, gy);

    float o = c4.w;
    float g = c5.x;
    bool iki = c5.y > 0.5;
    float otur = c5.z;
    bool zeminVar = c5.w > 0.5;
    float pay = c7.y;
    float kay = c7.z;
    float kenar = c7.w;
    float kalin = c8.x;
    float dolu = c6.w * (1.0 + 0.6 * c7.x);
    float disGuc = 0.30 + 1.1 * c7.x;

    float2 n;
    float d = Uzaklik(gp, c1, c4.x, n);
    float canlilik = 1.0;
    bool ikinci = false;

    if (iki) {
        float2 m;
        float b = Uzaklik(gp, c2, c4.y, m) + (1.0 - g) * 10.0 * o;
        float fark = max(kay - abs(d - b), 0.0) / kay;
        float az = fark * 0.5;
        float payB = b < d ? (1.0 - az) : az;
        ikinci = b < d;
        n += (m - n) * payB;
        d = min(d, b) - fark * fark * kay * 0.25;
        canlilik = 1.0 + (0.42 * g - 1.0) * payB;
    }

    if (d > pay) return float4(0.0, 0.0, 0.0, 0.0);

    float4 E = ikinci ? c2 : c1;
    float u0 = (gx - E.x + E.z) / (2.0 * E.z);
    float orta = 2.0 * u0 - 1.0;
    float gu = (u0 - 0.20) / 0.26;
    float ga = (u0 - 0.78) / 0.30;
    float gecis = saturate(u0);
    gecis = gecis * gecis * (3.0 - 2.0 * gecis);
    float3 col = c9.xyz + (c10.xyz - c9.xyz) * gecis;
    float kis = min(1.0, 0.62 / max(0.2126 * col.x + 0.7152 * col.y + 0.0722 * col.z, 0.01));
    float sUst = 0.22 + 0.78 * exp(-gu * gu);
    float sAlt = 0.30 + 0.70 * exp(-ga * ga);
    float sHavuz = 1.0 - 0.55 * orta * orta;
    float sSizinti = 1.0 - 0.5 * orta * orta;
    float3 sRGB = col * kis;

    float dik = saturate((gy - E.y + E.w) / (2.0 * E.w));
    float kum = (float)((((xi * 73) ^ (yi * 151)) * 37) & 63) / 64.0 / 255.0;
    float3 rgb = float3(0.0, 0.0, 0.0);

    if (d > 0.5) {
        if (dik > 0.0) {
            float dq = min(floor(d * 8.0), 1023.0) * 0.125;
            float sonmeV = exp(-dq / (5.0 * o)) * saturate((pay - dq) / pay);
            float si = disGuc * sonmeV * dik * dik * sSizinti;
            float tu = dolu * canlilik;
            float3 r0 = si * sRGB;
            rgb = float3(
                min(r0.x * tu + (r0.x > 0.004 ? kum : 0.0), 1.0),
                min(r0.y * tu + (r0.y > 0.004 ? kum : 0.0), 1.0),
                min(r0.z * tu + (r0.z > 0.004 ? kum : 0.0), 1.0)
            );
        }
    } else {
        float ic = saturate(0.5 - d);
        float egim = 0.0, ustIsik = 0.0, altIsik = 0.0, ters = 0.0, yuz = 0.0, boyN = 0.0;
        if (d > -kenar) {
            float t = max(-d / kenar, 0.02);
            float q = 1.0 - t;
            float q2 = q * q;
            float k = 1.0 - q2 * q2;
            float kok = sqrt(sqrt(k));
            float yan = -(n.x * 0.42 + n.y * 0.907);
            boyN = min(sqrt(n.x * n.x + n.y * n.y), 1.0);
            float eg = kalin / kenar * (q2 * q) / (kok * kok * kok) * boyN;
            egim = eg / sqrt(1.0 + eg * eg);
            yuz = max(yan, 0.0);
            ters = max(-yan, 0.0);
            ustIsik = yuz * yuz * sUst;
            altIsik = ters * sAlt;
        }
        float dx = (gx - c6.x) / (46.0 * o);
        float ly = (gy - c6.y) / (30.0 * o);
        float leke = exp(-dx * dx) * c6.z * exp(-ly * ly);
        float parilti = saturate(1.0 - dik / 0.46);
        float beyaz = 0.022 + 0.075 * parilti * parilti + 0.20 * egim * egim * egim * yuz + 0.05 * leke;
        float dH = (1.0 - dik) / 0.42;
        float havuz = exp(-dH * dH);
        float renkGuc = 0.035 + 0.26 * havuz * sHavuz + 0.34 * egim * egim * (0.15 + 0.85 * ters) + 0.10 * leke;
        float dq = min(floor(d * 8.0), 1023.0) * 0.125;
        float sonmeD = d > 0.0 ? exp(-dq / (5.0 * o)) * saturate((pay - dq) / pay) : 1.0;
        float sizinti = d < -1.0 ? 0.0 : (1.0 - ic) * disGuc * sonmeD * dik * dik * sSizinti;
        float tum = dolu * canlilik;
        float cr = 0.10 + 0.60 * altIsik;
        float cb = 0.06 + 0.80 * ustIsik + 0.34 * altIsik * altIsik + 0.45 * leke;
        float3 cizgi = float3(
            boyN > 0.0 ? saturate((1.5 * o + d - 0.22 * o) / (1.15 * o)) * boyN : 0.0,
            boyN > 0.0 ? saturate((1.5 * o + d) / (1.15 * o)) * boyN : 0.0,
            boyN > 0.0 ? saturate((1.5 * o + d + 0.22 * o) / (1.15 * o)) * boyN : 0.0
        );
        float3 f = ic * (sRGB * (renkGuc + cizgi * cr) + beyaz + cizgi * cb) + sizinti * sRGB;
        rgb = float3(
            min(f.x * tum + (f.x > 0.004 ? kum : 0.0), 1.0),
            min(f.y * tum + (f.y > 0.004 ? kum : 0.0), 1.0),
            min(f.z * tum + (f.z > 0.004 ? kum : 0.0), 1.0)
        );
    }

    float a = 0.0;
    if (zeminVar) {
        float ucA = c3.z - c4.z - 1.0;
        float ucB = c2.z - c4.y - 1.0;
        float ort = (otur > 0.0 && abs(gx - c3.x) > ucA) ? otur * Tasan(c3, c4.z, gp, o, 1.5) : 0.0;
        if (iki && abs(gx - c2.x) > ucB) ort = max(ort, g * Tasan(c2, c4.y, gp, o, 1.5));
        if (ort > 0.0) {
            rgb = min(rgb + c11.xyz * ort, 1.0);
            a = ort;
        }
    }

    return max(float4(rgb, a) - (0.5 / 255.0), 0.0);
}
";

    public const string Cubuk = @"
cbuffer CubukSabit : register(b0) {
    float4 c0; // W, H, o, guc
    float4 c1; // fx, fy, fg, yuk
    float4 c2; // yx, ay, as0, as1
    float4 c3; // renk0, renk1, renk2, zeminVar
    float4 c4; // renk3, renk4, renk5, 0
    float4 c5; // zemin[1] rgb/255, 0
};

Texture2D<float4> t0 : register(t0); // r=cubukBeyaz, g=cubukRenk, b=cubukCam, a=cubukKenar
Texture2D<float4> t1 : register(t1); // r=cubukOrt

float4 main(float4 pos : SV_Position) : SV_Target {
    if (pos.x >= c0.x || pos.y >= c0.y) return float4(0.0, 0.0, 0.0, 0.0);

    int xi = (int)pos.x;
    int yi = (int)pos.y;
    float4 m = t0.Load(int3(xi, yi, 0));
    float ort = t1.Load(int3(xi, yi, 0)).x;

    float o = c0.z;
    float guc = c0.w;
    float g = ((float)xi + 0.5) / c0.x;
    g = g * g * (3.0 - 2.0 * g);
    float3 col = c3.xyz + (c4.xyz - c3.xyz) * g;
    float lum = 0.2126 * col.x + 0.7152 * col.y + 0.0722 * col.z;
    float3 ton = col * min(1.0, 0.62 / max(lum, 0.01)) * guc;

    float fx = c1.x, fy = c1.y, fg = c1.z, yuk = c1.w;
    float ex = 170.0 * o;
    float b = m.x * guc;
    float r = m.y;

    float ly = ((float)yi - fy) / (30.0 * o);
    float lekeY = fg * exp(-ly * ly);
    if (lekeY > 0.002 && abs((float)xi - fx) < ex && m.z > 0.0) {
        float dx = ((float)xi - fx) / (62.0 * o);
        float leke = lekeY * exp(-dx * dx);
        b += leke * (0.05 * m.z + 0.42 * m.w) * guc;
        r += leke * (0.20 * m.z + 0.45 * m.w);
    }

    if (yuk > 0.0 && (float)yi < c2.y && (float)xi >= c2.z && (float)xi < c2.w && m.z > 0.0) {
        float dx = ((float)xi - c2.x) / (((float)xi > c2.x ? 34.0 : 95.0) * o);
        float dalga = yuk * exp(-dx * dx);
        b += dalga * (0.03 * m.z + 0.45 * m.w) * guc;
        r += dalga * (0.38 * m.z + 0.8 * m.w);
    }

    float3 rgb = min(b + r * ton, 1.0);
    float a = 0.0;
    if (ort > 0.0 && c3.w > 0.5) {
        rgb = min(rgb + c5.xyz * ort, 1.0);
        a = ort;
    }

    return max(float4(rgb, a) - (0.5 / 255.0), 0.0);
}
";
}
