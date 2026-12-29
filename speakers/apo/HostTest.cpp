// Runs RaveEq.dll the way Windows' sound engine does (aggregated COM object, same calls), but without registry, administrator or sound.
// Built with Microsoft's own headers, so our declarations in RaveEq.cpp are checked against the originals.
//   HostTest <RaveEq.dll> <reference.bin> [part]      no part: all parts, side by side. Returns the number of failures.
#include <initguid.h>
#include <windows.h>
#include <psapi.h>
#undef MIDL_INTERFACE                                   // so that the interface numbers come from Microsoft's header too
#define MIDL_INTERFACE(id) struct __declspec(uuid(id))
#undef __uuidof
#include <audioenginebaseapo.h>
#include <mmsystem.h>
#include <math.h>
#include <stdio.h>
#include <string.h>
#include <stdarg.h>
#include <algorithm>
#include <string>
#include <thread>
#include <vector>
using namespace std;
typedef vector<float> Sound;
static const double Pi = 3.14159265358979323846;

static const CLSID Ours = { 0x9144195B, 0x3B69, 0x44FE, { 0xB4, 0x3D, 0x63, 0x0A, 0x78, 0x32, 0xB7, 0x81 } };
static const PROPERTYKEY GuidKey = { { 0x1DA5D803, 0xD492, 0x4EDD, { 0x8C, 0x23, 0xE0, 0xC0, 0xFF, 0xEE, 0x7F, 0x0E } }, 4 };
static const float Ceiling = (float)pow(10, -1 / 20.0);
enum { Magic = 0, Version = 4, Turn = 8, Beat = 12, On = 16, Rate = 20, Level = 24, LimiterOn = 28, Top = 32, Count = 36, Filters = 64,
    Blocks = 512, RunsAt = 516, Channels = 520, State = 524, Reduction = 528 };
static int fails;
static decltype(&DllGetClassObject) getClass;
static decltype(&DllCanUnloadNow) canUnload;
static wstring folder;

static void Check(bool ok, const char* text, ...) {
    va_list a; va_start(a, text);
    if (!ok) fails++;
    printf(ok ? "  ok    " : "  FAIL  "); vprintf(text, a); printf("\n"); fflush(stdout);
}

static thread_local UINT64 seed = 0x9E3779B97F4A7C15;
static UINT64 Rnd() { seed ^= seed << 13; seed ^= seed >> 7; seed ^= seed << 17; return seed; }
static double Uni() { return (Rnd() >> 11) / 9007199254740992.0; }
static float Noise(double amp) { return (float)((Uni() * 2 - 1) * amp); }

// ---- What the sound engine hands over
struct Format : IAudioMediaType {
    UNCOMPRESSEDAUDIOFORMAT f; LONG refs = 1;
    Format(float rate, DWORD channels, DWORD bytes = 4) { f = { KSDATAFORMAT_SUBTYPE_IEEE_FLOAT_, channels, bytes, bytes * 8, rate, 0 }; }
    static constexpr GUID KSDATAFORMAT_SUBTYPE_IEEE_FLOAT_ = { 3, 0, 0x10, { 0x80, 0, 0, 0xAA, 0, 0x38, 0x9B, 0x71 } };
    STDMETHODIMP QueryInterface(REFIID, void**) override { return E_NOINTERFACE; }
    STDMETHODIMP_(ULONG) AddRef() override { return ++refs; }
    STDMETHODIMP_(ULONG) Release() override { return --refs; }
    STDMETHODIMP IsCompressedFormat(BOOL* b) override { *b = FALSE; return S_OK; }
    STDMETHODIMP IsEqual(IAudioMediaType*, DWORD*) override { return E_NOTIMPL; }
    STDMETHODIMP_(const WAVEFORMATEX*) GetAudioFormat() override { return nullptr; }
    STDMETHODIMP GetUncompressedAudioFormat(UNCOMPRESSEDAUDIOFORMAT* p) override { *p = f; return S_OK; }
};
struct Store : IPropertyStore {
    wstring guid;
    STDMETHODIMP QueryInterface(REFIID, void**) override { return E_NOINTERFACE; }
    STDMETHODIMP_(ULONG) AddRef() override { return 1; }
    STDMETHODIMP_(ULONG) Release() override { return 1; }
    STDMETHODIMP GetCount(DWORD*) override { return E_NOTIMPL; }
    STDMETHODIMP GetAt(DWORD, PROPERTYKEY*) override { return E_NOTIMPL; }
    STDMETHODIMP SetValue(REFPROPERTYKEY, REFPROPVARIANT) override { return E_NOTIMPL; }
    STDMETHODIMP Commit() override { return E_NOTIMPL; }
    STDMETHODIMP GetValue(REFPROPERTYKEY key, PROPVARIANT* v) override {
        PropVariantInit(v);
        if (memcmp(&key, &GuidKey, sizeof key)) return S_OK;
        v->vt = VT_LPWSTR;
        v->pwszVal = (LPWSTR)CoTaskMemAlloc((guid.size() + 1) * 2);
        wcscpy(v->pwszVal, guid.c_str());
        return S_OK;
    }
};
struct Outer : IUnknown {                               // the engine's wrapper around our object
    LONG refs = 1; IUnknown* inner = nullptr;
    STDMETHODIMP QueryInterface(REFIID id, void** out) override {
        if (id == IID_IUnknown) { *out = this; AddRef(); return S_OK; }
        return inner->QueryInterface(id, out);
    }
    STDMETHODIMP_(ULONG) AddRef() override { return ++refs; }
    STDMETHODIMP_(ULONG) Release() override { return --refs; }
};

// ---- The app's side of the settings file
static wstring NameOf(int id) { wchar_t t[64]; swprintf(t, 64, L"{%08x-1111-2222-3333-444444444444}", id); return t; }
static wstring PathOf(int id) { return folder + L"\\Pregame\\eq-" + NameOf(id) + L".bin"; }
static void Create(int id, DWORD size) {
    HANDLE h = CreateFileW(PathOf(id).c_str(), GENERIC_WRITE, 7, 0, CREATE_ALWAYS, 0, 0);
    vector<BYTE> zero(size); DWORD n;
    if (size) WriteFile(h, zero.data(), size, &n, 0);
    CloseHandle(h);
}
struct Page {
    BYTE* p = nullptr;
    explicit Page(int id, bool create = true) {
        if (create) Create(id, 1024);
        HANDLE h = CreateFileW(PathOf(id).c_str(), GENERIC_READ | GENERIC_WRITE, 7, 0, OPEN_EXISTING, 0, 0), m = CreateFileMappingW(h, 0, PAGE_READWRITE, 0, 0, 0);
        p = (BYTE*)MapViewOfFile(m, FILE_MAP_ALL_ACCESS, 0, 0, 0);
        CloseHandle(m); CloseHandle(h);
        if (create) { Put<UINT32>(Magic, 0x51455352); Put<UINT32>(Version, 1); }
    }
    ~Page() { UnmapViewOfFile(p); }
    template<class T> void Put(int at, T v) { *(volatile T*)(p + at) = v; }
    template<class T> T Get(int at) { return *(volatile T*)(p + at); }
    void Tick() { Put<UINT32>(Beat, Get<UINT32>(Beat) + 1); }
    void Set(UINT32 rate, const double* filters, UINT32 count, float level = 1, bool limiter = true, float top = Ceiling, UINT32 on = 1) {
        UINT32 turn = Get<UINT32>(Turn) | 1;
        Put(Turn, turn); MemoryBarrier();
        Put<UINT32>(On, on); Put(Rate, rate); Put(Level, level); Put<UINT32>(LimiterOn, limiter); Put(Top, top); Put(Count, count);
        if (count) memcpy(p + Filters, filters, count * 40);
        MemoryBarrier(); Put(Turn, turn + 1);
    }
    void Off() { UINT32 turn = Get<UINT32>(Turn) | 1; Put(Turn, turn); MemoryBarrier(); Put<UINT32>(On, 0); MemoryBarrier(); Put(Turn, turn + 1); }
};

// ---- One output with our add-on on it
struct Rig {
    Outer outer; Store store; Format format;
    IAudioProcessingObject* apo = nullptr; IAudioProcessingObjectRT* rt = nullptr; IAudioProcessingObjectConfiguration* conf = nullptr;
    UINT32 rate, channels, most, delay; UINT32 mostIn = most, mostOut = most, flagsOut = 0; bool beats = true; Page* page;
    Rig(int id, UINT32 rate, UINT32 channels, UINT32 most, Page* page) : format((float)rate, channels), rate(rate), channels(channels), most(most),
        delay((UINT32)floor(rate * 0.0015 + 0.5)), page(page) {
        IClassFactory* factory;
        if (getClass(Ours, IID_IClassFactory, (void**)&factory)) ExitProcess(99);
        if (factory->CreateInstance(&outer, IID_IUnknown, (void**)&outer.inner)) ExitProcess(98);
        factory->Release();
        outer.QueryInterface(__uuidof(IAudioProcessingObject), (void**)&apo);
        outer.QueryInterface(__uuidof(IAudioProcessingObjectRT), (void**)&rt);
        outer.QueryInterface(__uuidof(IAudioProcessingObjectConfiguration), (void**)&conf);
        store.guid = NameOf(id);
        APOInitSystemEffects init = {};
        init.APOInit.cbSize = sizeof init; init.APOInit.clsid = Ours; init.pAPOEndpointProperties = &store;
        if (apo->Initialize(sizeof init, (BYTE*)&init)) ExitProcess(97);
        if (Lock()) ExitProcess(96);
    }
    ~Rig() { conf->UnlockForProcess(); apo->Release(); rt->Release(); conf->Release(); outer.inner->Release(); }
    HRESULT Lock() {
        APO_CONNECTION_DESCRIPTOR in = { APO_CONNECTION_BUFFER_TYPE_ALLOCATED, 0, mostIn, &format, APO_CONNECTION_DESCRIPTOR_SIGNATURE }, out = in, *i = &in, *o = &out;
        out.u32MaxFrameCount = mostOut;
        return conf->LockForProcess(1, &i, 1, &o);
    }
    void Block(const float* in, float* out, UINT32 frames, APO_BUFFER_FLAGS flags = BUFFER_VALID) {
        if (page && beats) page->Tick();
        APO_CONNECTION_PROPERTY a = { (UINT_PTR)in, frames, flags, APO_CONNECTION_PROPERTY_SIGNATURE }, b = { (UINT_PTR)out, 0, BUFFER_INVALID, APO_CONNECTION_PROPERTY_SIGNATURE }, *i = &a, *o = &b;
        rt->APOProcess(1, &i, 1, &o);
        flagsOut = b.u32BufferFlags;
        if (b.u32ValidFrameCount != min(frames, most)) { Check(false, "wrong frame count"); }
    }
    // The whole sound in blocks; size 0: random sizes.
    Sound Play(const Sound& in, UINT32 size = 480, bool inPlace = true) {
        Sound out(in.size());
        UINT32 frames = (UINT32)(in.size() / channels);
        for (UINT32 at = 0, n; at < frames; at += n) {
            n = min(frames - at, size ? size : (UINT32)(1 + Rnd() % most));
            if (inPlace) memcpy(&out[(size_t)at * channels], &in[(size_t)at * channels], (size_t)n * channels * 4);
            Block(inPlace ? &out[(size_t)at * channels] : &in[(size_t)at * channels], &out[(size_t)at * channels], n);
        }
        return out;
    }
    void Quiet(double seconds) { Play(Sound((size_t)(rate * seconds) * channels)); }
};

static bool Finite(const Sound& s) { for (float v : s) if (!isfinite(v)) return false; return true; }
static Sound Sine(UINT32 rate, UINT32 channels, double hz, double amp, double seconds) {
    Sound s((size_t)(rate * seconds) * channels);
    for (size_t i = 0; i < s.size(); i++) s[i] = (float)(amp * sin(2 * Pi * hz * (i / channels) / rate));
    return s;
}
// Output is the input, `delay` frames later, bit for bit. `before` frames of earlier sound are not looked at.
static bool Exact(const Sound& in, const Sound& out, size_t shift, size_t skip = 0) {
    return !memcmp(&out[max(shift, skip)], &in[max(shift, skip) - shift], (out.size() - max(shift, skip)) * 4);
}
static double Far(const Sound& a, const Sound& b) { double w = 0; for (size_t i = 0; i < a.size(); i++) w = max(w, fabs((double)a[i] - b[i])); return w; }

struct Curve { int rate, count; double f[50]; double at[40][2]; };
struct Whole { int rate, count; double f[50]; Sound in, out; };
static vector<Curve> curves; static vector<Whole> wholes;
static void Load(const char* path) {
    FILE* f = fopen(path, "rb"); int n = 0; size_t ok = fread(&n, 4, 1, f);
    curves.resize(n);
    for (Curve& c : curves) { ok += fread(&c.rate, 4, 2, f); ok += fread(c.f, 8, 50, f); ok += fread(c.at, 8, 80, f); }
    ok += fread(&n, 4, 1, f);
    wholes.resize(n);
    for (Whole& w : wholes) {
        ok += fread(&w.rate, 4, 2, f); ok += fread(w.f, 8, 50, f); ok += fread(&n, 4, 1, f);
        w.in.resize(n * 2); w.out.resize(n * 2);
        ok += fread(w.in.data(), 4, n * 2, f); ok += fread(w.out.data(), 4, n * 2, f);
    }
    fclose(f);
    if (!ok) ExitProcess(95);
}
static const Curve& Find(int rate, int setting) { int k = 0; for (Curve& c : curves) if (c.rate == rate && k++ == setting) return c; abort(); }

// ---- The parts
static void Response() {
    double worst = 0; bool delays = true;
    for (size_t k = 0; k < curves.size(); k++) {
        const Curve& c = curves[k];
        Page page(1); page.Set(c.rate, c.f, c.count, 1, false);
        Rig rig(1, c.rate, 2, c.rate / 100, &page);
        rig.Quiet(0.1);
        Sound in((size_t)c.rate * 2 * 3);
        in[0] = 0.5f; in[1] = -0.25f;
        Sound out = rig.Play(in, c.rate / 100);
        double first = 0.5; for (int j = 0; j < c.count; j++) first *= c.f[j * 5];
        for (UINT32 i = 0; i < rig.delay * 2; i++) delays &= out[i] == 0;
        delays &= fabs(out[rig.delay * 2] - first) < 1e-6 && page.Get<UINT32>(State) == 1;
        double off = 0;
        for (auto& at : c.at) {
            if (at[0] > 0.49 * c.rate) continue;
            double w = 2 * Pi * at[0] / c.rate, cw = cos(w), sw = sin(w), cr = 1, ci = 0, re = 0, im = 0;
            for (size_t i = rig.delay * 2; i < out.size(); i += 2) {
                re += out[i] * cr; im -= out[i] * ci;
                double t = cr * cw - ci * sw; ci = cr * sw + ci * cw; cr = t;
            }
            off = max(off, fabs(20 * log10(sqrt(re * re + im * im) / 0.5) - at[1]));
        }
        worst = max(worst, off);
        if (k % 6 == 5) { Check(worst <= 0.05, "response, 6 slider settings at 40 frequencies, %d Hz: worst %.5f dB from ResponseDb", c.rate, worst); worst = 0; }
    }
    Check(delays, "impulse comes out after exactly 1.5 ms (66, 72, 144, 288 frames), nothing before it");
    for (const Whole& w : wholes) {
        Page page(1); page.Set(w.rate, w.f, w.count);
        Rig rig(1, w.rate, 2, 480, &page);
        rig.Quiet(0.5);
        double apart = Far(rig.Play(w.in), w.out);
        Check(apart < 1e-5, "loud music, 6 s, %d Hz, %s: at most %.3g from Equalizer.cs + Limiter.cs", w.rate, w.f[0] == 1 ? "flat + limiter" : "bands + limiter", apart);
    }
}

static void Untouched() {
    const Curve& c = Find(48000, 0);
    Sound any(48000 * 2), low(48000 * 2);
    for (float& v : any) { UINT32 b = (UINT32)Rnd(); memcpy(&v, &b, 4); }       // every bit pattern, also NaN, infinity and tiny numbers
    for (float& v : low) { v = Noise(0.85); if (Rnd() % 9 == 0) v *= 1e-38f; }
    for (int inPlace = 0; inPlace < 2; inPlace++) {
        DeleteFileW(PathOf(2).c_str());
        { Rig rig(2, 48000, 2, 480, nullptr); Check(Exact(any, rig.Play(any, 0, inPlace), 144), "no file: bit for bit, 72 frames later%s", inPlace ? ", in place" : ""); }
        Page page(2);
        { Rig rig(2, 48000, 2, 480, &page); Check(Exact(any, rig.Play(any, 0, inPlace), 144) && page.Get<UINT32>(State) == 0, "off: bit for bit, state 0"); }
        page.Set(48000, c.f, c.count);
        { Rig rig(2, 48000, 2, 480, &page); rig.beats = false;
          bool same = Exact(any, rig.Play(any, 0, inPlace), 144);
          Check(same && page.Get<UINT32>(State) == 0, "on, but the beat has not moved since loading: bit for bit, state 0");
          Sound more; for (int i = 0; i < 4; i++) more.insert(more.end(), any.begin(), any.end());
          same = Exact(more, rig.Play(more, 0, inPlace), 144, 144);
          Check(same && page.Get<UINT32>(State) == 4, "  the same after 3 s: bit for bit, state 4"); }
        page.Off();
        { Rig rig(2, 48000, 2, 480, &page); rig.beats = false;
          Sound more; for (int i = 0; i < 4; i++) more.insert(more.end(), any.begin(), any.end());
          Check(Exact(more, rig.Play(more), 144) && page.Get<UINT32>(State) == 0, "off without a beat for 4 s: bit for bit, state stays 0"); }
        const double flat[5] = { 1, -1.5, 0.7, -1.5, 0.7 };
        double flats[50]; for (int i = 0; i < 50; i++) flats[i] = flat[i % 5];
        page.Set(48000, flats, 10);
        { Rig rig(2, 48000, 2, 480, &page);
          rig.Quiet(0.1);
          Check(Exact(low, rig.Play(low, 0, inPlace), 144) && page.Get<UINT32>(State) == 1, "on, all bands flat, limiter on, below the ceiling: bit for bit, state 1");
          page.Set(48000, c.f, c.count, 0.5f); rig.Play(any); rig.Play(low);
          page.Off(); rig.Play(low); rig.Play(low);
          Check(Exact(any, rig.Play(any, 0, inPlace), 144, 144), "  bit for bit again within 2 s after bands, level and limiter went off"); }
        page.Set(44100, c.f, c.count);
        { Rig rig(2, 48000, 2, 480, &page); Check(Exact(any, rig.Play(any, 0, inPlace), 144) && page.Get<UINT32>(State) == 2 && page.Get<UINT32>(RunsAt) == 48000 && page.Get<UINT32>(Channels) == 2, "made for another rate: bit for bit, state 2, real rate reported"); }
    }
}

static void CeilingHeld() {
    Page page(3);
    double loudest = 0, energy = 0; UINT64 over = 0, samples = 0; bool finite = true, right = true;
    for (float top : { Ceiling, 0.5f, 0.1f }) {
        const Curve& c = Find(48000, 2);                // all bands at +12
        page.Set(48000, c.f, c.count, 1, true, top);
        Rig rig(3, 48000, 2, 4800, &page);
        rig.Quiet(0.1);
        double most = 0;
        for (int part = 0; part < (top == Ceiling ? 300 : 30); part++) {        // 2 s each: 10 minutes, then 1 and 1
            Sound s(96000 * 2);
            int kind = part % 10; double hz = 20 * pow(1000, Uni()), amp = part % 3 ? 1 : Uni(), phase = 0;
            for (size_t i = 0; i < s.size() / 2; i++) {
                double t = i / 48000.0, v;
                phase += 2 * Pi * hz * (kind == 3 ? pow(1000 / hz * 20, t / 2) : 1) / 48000;
                switch (kind) {
                    case 0: v = Uni() * 2 - 1; break;
                    case 1: v = sin(phase); break;
                    case 2: v = sin(phase) < 0 ? -1 : 1; break;
                    case 3: v = sin(phase); break;
                    case 4: v = Rnd() % 4800 ? 0 : 1; break;                        // single full scale samples
                    case 5: v = fmod(t, 0.5) < 0.02 ? (Rnd() & 1 ? 1 : -1) : 0; break;  // bursts out of silence
                    case 6: v = sin(2 * Pi * 31 * t) < 0 ? -1 : 1; break;
                    case 7: v = Rnd() & 1 ? 1 : -1; break;
                    case 8: v = sin(phase) * (Rnd() % 2000 ? 0.05 : 1); break;
                    default: v = i % 2 ? 1 : -1;
                }
                s[i * 2] = (float)(v * amp); s[i * 2 + 1] = (float)(kind & 1 ? v * amp : -v * amp * Uni());
            }
            Sound out = rig.Play(s, 0, part & 1);
            finite &= Finite(out);
            for (float v : out) { most = max(most, (double)fabsf(v)); over += fabsf(v) > top; energy += v * v; samples++; }
        }
        right &= most > top * 0.99 && page.Get<UINT32>(State) == 1 && page.Get<float>(Reduction) >= 0;
        loudest = max(loudest, most / top);
    }
    Check(!over && finite && right, "+12 dB on all bands, full scale input, 12 minutes in blocks of 1 to 4800: %llu of %llu samples over the ceiling, highest %.6f of it, rms %.3f",
        over, samples, loudest, sqrt(energy / samples));
}

struct Steps { double first, second; };
static Steps Largest(const Sound& s, size_t from, size_t to) {
    Steps w = { 0, 0 };
    for (size_t i = from + 4; i < to; i++) {
        w.first = max(w.first, fabs((double)s[i] - s[i - 2]));
        w.second = max(w.second, fabs((double)s[i] - 2.0 * s[i - 2] + s[i - 4]));
    }
    return w;
}
static void Clicks() {
    const Curve &a = Find(48000, 0), &b = Find(48000, 1);
    // A steady tone; the change comes after 1 s. A jump of size d hidden inside a smooth tone adds d to the second difference, so
    // what that has more than the steady tone is the largest hidden jump. The corner where a 30 ms glide starts gives up to 0.0004.
    // A ceiling that comes down clips the 1.5 ms already on their way, so there only the step counts; the app never changes the ceiling.
    auto Case = [&](const char* name, double hz, double amp, double seconds, void (*before)(Page&, const Curve&, const Curve&), void (*change)(Page&, const Curve&, const Curve&, Rig&), UINT32 state) {
        Page page(4); before(page, a, b);
        Rig rig(4, 48000, 2, 480, &page);
        Sound in = Sine(48000, 2, hz, amp, 2 + seconds), out;
        size_t second = 48000 * 2;
        for (size_t at = 0; at < in.size(); at += 960) {
            if (at == second * 3 / 2) change(page, a, b, rig);
            Sound part = rig.Play(Sound(in.begin() + at, in.begin() + at + 960));
            out.insert(out.end(), part.begin(), part.end());
        }
        Steps s1 = Largest(out, second, second * 3 / 2), s2 = Largest(out, out.size() - second / 4, out.size()), all = Largest(out, second, out.size());
        double r1 = all.first / max(s1.first, s2.first), hidden = all.second - max(s1.second, s2.second);
        bool ceilingMoves = !strncmp(name, "ceiling", 7);
        Check(r1 < 1.05 && (hidden < 0.0005 || ceilingMoves) && page.Get<UINT32>(State) == state, "%-44s largest step %.6f, steady %.6f (x%.3f); hidden jump %.6f", name, all.first, max(s1.first, s2.first), r1, hidden);
    };
    auto set = [](Page& p, const Curve& a, const Curve&) { p.Set(48000, a.f, 10, 0.7f); };
    auto off = [](Page&, const Curve&, const Curve&) {};
    for (double hz : { 60.0, 200.0, 997.0 }) {
        printf("  tone of %.0f Hz\n", hz);
        Case("on", hz, 0.25, 1, off, [](Page& p, const Curve& a, const Curve&, Rig&) { p.Set(48000, a.f, 10, 0.7f); }, 1);
        Case("off", hz, 0.25, 1, set, [](Page& p, const Curve&, const Curve&, Rig&) { p.Off(); }, 0);
        Case("other bands", hz, 0.25, 1, set, [](Page& p, const Curve&, const Curve& b, Rig&) { p.Set(48000, b.f, 10, 0.7f); }, 1);
        Case("fewer filters (10 to 3)", hz, 0.25, 1, set, [](Page& p, const Curve& a, const Curve&, Rig&) { p.Set(48000, a.f, 3, 0.7f); }, 1);
        Case("level 0.7 to 0.1", hz, 0.25, 1, set, [](Page& p, const Curve& a, const Curve&, Rig&) { p.Set(48000, a.f, 10, 0.1f); }, 1);
        Case("limiter off, while it is cutting", hz, 0.8, 1, [](Page& p, const Curve& a, const Curve&) { p.Set(48000, a.f, 0, 1, true, 0.5f); }, [](Page& p, const Curve& a, const Curve&, Rig&) { p.Set(48000, a.f, 0, 1, false, 0.5f); }, 1);
        Case("limiter on, with something to cut", hz, 0.8, 1, [](Page& p, const Curve& a, const Curve&) { p.Set(48000, a.f, 0, 1, false, 0.5f); }, [](Page& p, const Curve& a, const Curve&, Rig&) { p.Set(48000, a.f, 0, 1, true, 0.5f); }, 1);
        Case("ceiling 0.5 to 0.3, while cutting", hz, 0.8, 1, [](Page& p, const Curve& a, const Curve&) { p.Set(48000, a.f, 0, 1, true, 0.5f); }, [](Page& p, const Curve& a, const Curve&, Rig&) { p.Set(48000, a.f, 0, 1, true, 0.3f); }, 1);
        Case("refused values", hz, 0.25, 1, set, [](Page& p, const Curve& a, const Curve&, Rig&) { p.Set(48000, a.f, 10, NAN); }, 3);
        Case("wrong rate", hz, 0.25, 1, set, [](Page& p, const Curve& a, const Curve&, Rig&) { p.Set(44100, a.f, 10, 0.7f); }, 2);
        Case("app is gone (3 s without a beat)", hz, 0.25, 4, set, [](Page&, const Curve&, const Curve&, Rig& r) { r.beats = false; }, 4);
    }
    // A slider dragged about: new bands and level every block, so every glide starts in the middle of the last one.
    Page page(4); Rig rig(4, 48000, 2, 480, &page);
    Sound in = Sine(48000, 2, 200, 0.25, 5), out;
    page.Set(48000, a.f, 10); double steady = 0; { Rig r(4, 48000, 2, 480, &page); Sound s = r.Play(in); steady = Largest(s, 96000, s.size()).first; }
    page.Set(48000, b.f, 10); { Rig r(4, 48000, 2, 480, &page); Sound s = r.Play(in); steady = max(steady, Largest(s, 96000, s.size()).first); }
    for (size_t at = 0; at < in.size(); at += 960) {
        const Curve& c = at / 960 % 2 ? a : b;
        page.Set(48000, c.f, 10, (float)(0.6 + 0.4 * Uni()));
        Sound part = rig.Play(Sound(in.begin() + at, in.begin() + at + 960));
        out.insert(out.end(), part.begin(), part.end());
    }
    double most = Largest(out, 0, out.size()).first;
    Check(most < steady * 1.05, "new bands and level every 10 ms for 5 s: largest step %.6f, steady %.6f", most, steady);
    // How long until untouched: exactly 3 s of sound without a beat plus the glide.
    page.Set(48000, a.f, 10); { Rig r(4, 48000, 2, 480, &page); r.Quiet(0.2); r.beats = false; int blocks = 0; Sound s(960); while (page.Get<UINT32>(State) != 4 && blocks < 999) { r.Play(s); blocks++; }
      int back = 0; r.beats = true; while (page.Get<UINT32>(State) != 1 && back < 99) { r.Play(s); back++; }
      Check(blocks == 300 && back == 1, "app gone is noticed after %.2f s of sound, its return within %d block", blocks / 100.0, back); }
}

static void Shapes() {
    const Curve& c = Find(48000, 0);
    bool same = true, fence = true, states = true; double worst = 0; int runs = 0;
    for (UINT32 ch : { 1, 2, 6, 8, 16, 40 }) {
        Page page(5); page.Set(48000, c.f, c.count, 0.7f);
        Sound in((size_t)24000 * ch);
        for (size_t i = 0; i < in.size(); i++) in[i] = Noise(i % 7 ? 0.4 : 1.4);
        Sound expect; { Rig r(5, 48000, ch, 480, &page); r.Quiet(0.1); expect = r.Play(in); }
        for (UINT32 size : { 1, 7, 128, 441, 480, 1056, 4800, 0 })
            for (int inPlace = 0; inPlace < 2; inPlace++) {
                Rig r(5, 48000, ch, 4800, &page); r.Quiet(0.1);
                worst = max(worst, Far(r.Play(in, size, inPlace), expect)); runs++;
                states &= page.Get<UINT32>(State) == 1 && page.Get<UINT32>(Channels) == ch;
            }
        // Without the shared limiter every channel must be what it is alone.
        page.Set(48000, c.f, c.count, 0.7f, false);
        Sound all, one(24000), alone; { Rig r(5, 48000, ch, 480, &page); r.Quiet(0.1); all = r.Play(in); }
        UINT32 pick = ch - 1;
        for (int i = 0; i < 24000; i++) one[i] = in[i * ch + pick];
        { Rig r(5, 48000, 1, 480, &page); r.Quiet(0.1); alone = r.Play(one); }
        for (int i = 0; i < 24000; i++) same &= alone[i] == all[i * ch + pick];
        // Not one byte outside the buffer, also when more frames are announced than were agreed.
        for (UINT32 frames : { 480u, 5000u }) {
            Rig r(5, 48000, ch, 480, &page); r.Quiet(0.1);
            Sound guard((size_t)(480 + 2) * ch, 123.0f), src((size_t)5000 * ch, 0.1f);
            r.Block(src.data(), &guard[ch], frames);
            for (UINT32 k = 0; k < ch; k++) fence &= guard[k] == 123 && guard[(size_t)481 * ch + k] == 123;
        }
    }
    Check(worst < 2e-6 && states, "1, 2, 6, 8, 16, 40 channels in blocks of 1, 7, 128, 441, 480, 1056, 4800 and random, in place and separate (%d runs): at most %.3g apart", runs, worst);
    Check(same, "each channel is what it is alone, bit for bit (limiter off)");
    Check(fence, "nothing written outside the buffer");

    // Silent blocks: rubbish in the buffer must not be heard, the tail must be the true one, then nothing is done.
    Page page(5); const Curve& loud = Find(48000, 2); page.Set(48000, loud.f, loud.count, 0.7f);
    Sound in(9600), zero(960), rubbish(960, NAN);
    for (float& v : in) v = Noise(0.3);
    Rig flagged(5, 48000, 2, 480, &page), plain(5, 48000, 2, 480, &page);
    flagged.Quiet(0.1); plain.Quiet(0.1); flagged.Play(in); plain.Play(in);
    double apart = 0, tail = 0; int blocks = 0; bool finite = true;
    for (; blocks < 2000; blocks++) {
        Sound a(960), b = plain.Play(zero);
        flagged.Block(rubbish.data(), a.data(), 480, BUFFER_SILENT);
        finite &= Finite(a); apart = max(apart, Far(a, b));
        for (float v : a) if (fabsf(v) > 1e-5) tail = blocks * 10 + 10;
        if (flagged.flagsOut == BUFFER_SILENT) { for (float v : a) finite &= v == 0; break; }
    }
    Check(finite && apart < 1e-6 && blocks > 17 && blocks < 1500, "silent blocks full of NaN: tail above -100 dB for %.0f ms, right within %.3g, \"silent\" again after %d ms", tail, apart, blocks * 10);
    Sound a(960); flagged.Block(in.data(), a.data(), 480); Check(flagged.flagsOut == BUFFER_VALID && Finite(a), "sound after silence is valid again");
}

static bool Wants(BYTE* b, UINT32 rate, UINT32& state) {         // the test's own reading of the contract
    auto u = [&](int at) { UINT32 v; memcpy(&v, b + at, 4); return v; }; auto f = [&](int at) { float v; memcpy(&v, b + at, 4); return v; };
    state = 0;
    if (u(Turn) & 1) return false;
    if (u(Magic) != 0x51455352 || u(Version) != 1 || u(On) > 1) { state = 3; return false; }
    if (!u(On)) return false;
    bool good = isfinite(f(Level)) && f(Level) >= 0 && f(Level) <= 1 && u(LimiterOn) < 2 && isfinite(f(Top)) && f(Top) >= 0.1f && f(Top) <= 1 && u(Count) <= 10;
    for (UINT32 j = 0; good && j < u(Count); j++) {
        double c[5]; memcpy(c, b + Filters + j * 40, 40);
        for (double v : c) good &= isfinite(v) && fabs(v) <= 100;
        good &= fabs(c[4]) < 1 && fabs(c[3]) < 1 + c[4];
    }
    state = !good ? 3 : u(Rate) == rate ? 1 : 2;
    return state == 1;
}
static void Fuzz(int part) {
    seed += part * 7919;
    int id = 100 + part; Page page(id); Rig rig(id, 48000, 2, 480, &page);
    const float oddF[] = { NAN, INFINITY, -INFINITY, -1, 1e-42f, 1e38f, 0, 1, 2, 0.09f, 0.1f, 0.5f };
    const double oddD[] = { NAN, INFINITY, -INFINITY, 1e300, -1e300, 5e-324, 1, -1, 2, -2, 0.9999999, 100, -100, 100.1, 0 };
    int bad = 0, exact = 0, counts[5] = {}; double loudest = 0; const int N = 25000;
    for (int n = 0; n < N; n++) {
        const Curve& c = Find(48000, Rnd() % 6);
        rig.conf->UnlockForProcess();
        page.Put<UINT32>(Magic, 0x51455352); page.Put<UINT32>(Version, 1);
        page.Set(48000, c.f, c.count, (float)Uni(), Rnd() & 1);
        BYTE b[1024]; memcpy(b, page.p, 1024);
        switch (n % 6) {
            case 0: for (BYTE& v : b) v = (BYTE)Rnd(); if (n % 12) { UINT32 m = 0x51455352, one = 1; memcpy(b, &m, 4); memcpy(b + 4, &one, 4); memcpy(b + On, &one, 4); b[Turn] &= 254; } break;
            case 1: for (int k = 1 + Rnd() % 8; k--;) b[Rnd() % 512] ^= 1 << Rnd() % 8; break;
            case 2: { float v = oddF[Rnd() % 12]; memcpy(b + 4 * (Rnd() % 10), &v, 4); break; }
            case 3: { double v = oddD[Rnd() % 15]; memcpy(b + Filters + 8 * (Rnd() % 50), &v, 8); break; }
            case 4: for (int j = 0; j < 10; j++) {                          // allowed, but as wild as can be
                double a2 = Rnd() & 1 ? 1 - pow(10, -16 * Uni()) : Uni() * 2 - 1, a1 = (1 + a2) * (Rnd() & 1 ? 1 - 1e-15 : Uni() * 2 - 1), v[5] = { Uni() * 200 - 100, Uni() * 200 - 100, Uni() * 200 - 100, a1, a2 };
                memcpy(b + Filters + j * 40, v, 40); } break;
            case 5: b[Turn] |= 1; for (int k = On + Rnd() % 440; k < 464; k++) b[k] = (BYTE)Rnd(); break;       // written half
        }
        memcpy(page.p, b, 1024);
        UINT32 state, was = page.Get<UINT32>(Blocks); bool works = Wants(b, 48000, state);
        if (rig.Lock()) { bad++; continue; }
        Sound in(6 * 960); for (float& v : in) v = Noise(1);
        Sound out = rig.Play(in);
        bool ok = Finite(out) && page.Get<UINT32>(State) == state && page.Get<UINT32>(Blocks) == was + 6;
        if (!works) { bool e = Exact(in, out, 144); ok &= e; exact += e; }
        for (float v : out) loudest = max(loudest, (double)fabsf(v));
        counts[state]++; bad += !ok;
    }
    Check(!bad, "%d damaged files: %d wrong. State 0: %d, 1: %d, 2: %d, 3: %d. Untouched ones bit for bit: %d. Always finite, loudest %.0f", N, bad, counts[0], counts[1], counts[2], counts[3], exact, loudest);
}

static void Files() {
    const Curve& c = Find(48000, 0);
    Sound in(9600 * 2); for (float& v : in) v = Noise(0.5);
    // Rubbish written into the live file by another thread, without any respect for the turn.
    { Page page(6); page.Set(48000, c.f, 10); Rig rig(6, 48000, 2, 480, &page);
      volatile bool stop = false; bool finite = true; UINT32 was = page.Get<UINT32>(Blocks);
      thread vandal([&] { seed = 77; while (!stop) { int at = 8 + (int)(Rnd() % 456); if (at < Turn + 4) page.Tick(), page.Put<UINT32>(Turn, (UINT32)Rnd()); else page.p[at] = (BYTE)Rnd();
          if (Rnd() % 50 == 0) page.Set(48000, c.f, 10); } });
      for (int i = 0; i < 1000; i++) finite &= Finite(rig.Play(in));
      stop = true; vandal.join();
      Check(finite && page.Get<UINT32>(Blocks) == was + 20000, "another thread writes rubbish into the live file for 200 s of sound: finite, all 20000 blocks handled"); }
    for (int size : { -1, 0, 10, 1023, 1025, 65536 }) {
        DeleteFileW(PathOf(7).c_str()); if (size >= 0) Create(7, size);
        Rig rig(7, 48000, 2, 480, nullptr); Check(Exact(in, rig.Play(in), 144), size < 0 ? "file missing: bit for bit" : "file of %d bytes: bit for bit", size);
    }
    DeleteFileW(PathOf(7).c_str()); CreateDirectoryW(PathOf(7).c_str(), 0);
    { Rig rig(7, 48000, 2, 480, nullptr); Check(Exact(in, rig.Play(in), 144), "a folder in place of the file: bit for bit"); }
    RemoveDirectoryW(PathOf(7).c_str());
    { Page page(7); page.Set(48000, c.f, 10);
      SetFileAttributesW(PathOf(7).c_str(), FILE_ATTRIBUTE_READONLY);
      Rig rig(7, 48000, 2, 480, &page); Check(Exact(in, rig.Play(in), 144) && page.Get<UINT32>(Blocks) == 0, "read only file: bit for bit");
      SetFileAttributesW(PathOf(7).c_str(), FILE_ATTRIBUTE_NORMAL); }
    { HANDLE h = CreateFileW(PathOf(7).c_str(), GENERIC_READ, 0, 0, OPEN_EXISTING, 0, 0);
      Rig rig(7, 48000, 2, 480, nullptr); Check(h != INVALID_HANDLE_VALUE && Exact(in, rig.Play(in), 144), "file held open by another program: bit for bit"); CloseHandle(h); }
    { Page page(7); page.Set(48000, c.f, 10); Rig rig(7, 48000, 2, 480, &page); Sound before = rig.Play(in);
      HANDLE h = CreateFileW(PathOf(7).c_str(), GENERIC_WRITE, 7, 0, OPEN_EXISTING, 0, 0); LARGE_INTEGER z = {}; SetFilePointerEx(h, z, 0, FILE_BEGIN);
      BOOL cut = SetEndOfFile(h); DWORD why = GetLastError(); CloseHandle(h);
      BOOL gone = DeleteFileW(PathOf(7).c_str()); Sound after = rig.Play(in); page.Off(); rig.Play(in); rig.Quiet(1.5); rig.Quiet(1.5);
      Check(!cut && Finite(after) && page.Get<UINT32>(State) == 0, "live file: shortening refused by Windows (%lu), deleting %s, sound goes on", why, gone ? "allowed" : "refused");
      Check(Exact(in, rig.Play(in), 144), "  and the deleted file is still obeyed"); }
    Sound usual; { Page page(7); page.Set(48000, c.f, 10); Rig rig(7, 48000, 2, 480, &page); usual = rig.Play(in); }
    // A block limit of 0 is no limit. Rig::Block checks the frame count of the one block that is too long.
    for (int side = 0; side < 3; side++) {
        Page page(7); page.Set(48000, c.f, 10); Rig rig(7, 48000, 2, 480, &page); rig.conf->UnlockForProcess();
        if (side != 1) rig.mostIn = 0;
        if (side != 0) rig.mostOut = 0;
        if (side == 2) rig.most = ~0u;
        bool ok = rig.Lock() == S_OK && rig.Play(in) == usual; Sound big(2 * 4800); rig.Block(big.data(), big.data(), 4800);
        Check(ok, "block limit 0 on %s: as usual", side == 0 ? "the input" : side == 1 ? "the output" : "both sides");
    }
    // Windows refuses to lock the page in memory: works as usual.
    { Page page(7); page.Set(48000, c.f, 10);
      SetProcessWorkingSetSize(GetCurrentProcess(), 60 * 4096, 400 * 4096);
      BYTE* fill = (BYTE*)VirtualAlloc(0, 4096 * 4096, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE); int k = 0; while (k < 4096 && VirtualLock(fill + k * 4096, 4096)) k++;
      { Rig rig(7, 48000, 2, 480, &page); Check(k < 4096 && rig.Play(in) == usual && page.Get<UINT32>(State) == 1 && page.Get<UINT32>(Blocks), "page cannot be locked in memory (after %d pages): as usual", k); }
      VirtualFree(fill, 0, MEM_RELEASE); }
#if !__has_feature(address_sanitizer)
    { Page page(7); page.Set(48000, c.f, 10); Rig rig(7, 48000, 2, 480, &page); Sound out(960);
      rig.Block((float*)16, out.data(), 480); rig.Block(in.data(), out.data(), 480);
      Check(!memcmp(in.data(), out.data(), 3840), "a fault inside is caught, and the sound goes on without us"); }
#endif
}

// The app's real code (Inside.cs) in a process of its own, and the add-on fed in real time.
static void App(const wstring& program) {
    Page page(11); Rig rig(11, 48000, 2, 480, &page); rig.beats = false;
    rig.Quiet(0.1);
    wstring line = L"\"" + program + L"\" \"" + folder + L"\\Pregame\" {0.0.0.00000000}." + NameOf(11);
    STARTUPINFOW si = {}; si.cb = sizeof si; PROCESS_INFORMATION pi = {};
    if (!CreateProcessW(0, &line[0], 0, 0, FALSE, CREATE_NO_WINDOW, 0, 0, &si, &pi)) { Check(false, "cannot start the app side"); return; }
    string states = "0"; bool same = false; const Curve& c = Find(48000, 0);
    Sound s = Sine(48000, 2, 1000, 1.6, 0.01), out(960);
    auto step = [&] { rig.Block(s.data(), out.data(), 480); char now = (char)('0' + page.Get<UINT32>(State)); if (now != states.back()) states += now;
        if (now == '1') same |= !memcmp(page.p + Filters, c.f, 400) && page.Get<float>(Level) == 1 && page.Get<float>(Top) == Ceiling; };
    timeBeginPeriod(1);
    while (WaitForSingleObject(pi.hProcess, 9) == WAIT_TIMEOUT) step();
    timeEndPeriod(1);
    DWORD code; GetExitCodeProcess(pi.hProcess, &code); CloseHandle(pi.hProcess); CloseHandle(pi.hThread);
    for (int i = 0; i < 301; i++) step();
    Check(code == 7 && same && states == "01014", "the app's Inside.cs: on, off, on, vanished: states %s, its view %lu (7 = working, right numbers)", states.c_str(), code);
}

static void Life() {
    const Curve &a = Find(48000, 0), &b = Find(48000, 2);
    Page p1(8), p2(9); p1.Set(48000, a.f, 10); p2.Set(48000, b.f, 10, 0.5f);
    {
        Format f48(48000, 2), f44(44100, 2), f6(48000, 6), i16(48000, 2, 2); Rig rig(8, 48000, 2, 480, &p1);
        IAudioMediaType* got = nullptr; HNSTIME time = 0; APO_REG_PROPERTIES* reg = nullptr; IUnknown *x = nullptr, *y = nullptr, *z = nullptr; UINT32 n = 0;
        bool ok = rig.apo->IsInputFormatSupported(nullptr, &f48, &got) == S_OK && got == &f48; got = nullptr;
        ok &= rig.apo->IsOutputFormatSupported(&f48, &f44, &got) == S_FALSE && got == &f48; got = nullptr;
        ok &= rig.apo->IsInputFormatSupported(&f6, &f6, &got) == S_OK && got == &f6; got = nullptr;
        ok &= rig.apo->IsInputFormatSupported(nullptr, &i16, &got) == APOERR_FORMAT_NOT_SUPPORTED && !got && rig.apo->IsInputFormatSupported(nullptr, nullptr, &got) == E_POINTER;
        Check(ok, "format questions: yes, no with the other side's format, no");
        ok = rig.apo->GetLatency(&time) == S_OK && time == 15000 && rig.apo->GetInputChannelCount(&n) == S_OK && n == 2 && rig.rt->CalcInputFrames(480) == 480 && rig.rt->CalcOutputFrames(480) == 480;
        ok &= rig.Lock() == APOERR_APO_LOCKED && rig.apo->Initialize(0, nullptr) == APOERR_ALREADY_INITIALIZED && rig.apo->Reset() == S_OK;
        ok &= rig.apo->GetRegistrationProperties(&reg) == S_OK && reg->clsid == Ours && reg->Flags == 15 && !wcscmp(reg->szFriendlyName, L"Pregame Equalizer")
            && reg->u32MaxInstances == 0xFFFFFFFF && reg->u32NumAPOInterfaces == 1 && reg->iidAPOInterfaceList[0] == __uuidof(IAudioProcessingObject);
        Check(ok, "latency %lld x 100 ns reported, already locked and already initialized answered, registration data right", time); CoTaskMemFree(reg);
        rig.apo->QueryInterface(IID_IUnknown, (void**)&x); rig.rt->QueryInterface(IID_IUnknown, (void**)&y);
        ok = x == &rig.outer && y == x && rig.rt->QueryInterface(__uuidof(IAudioSystemEffects), (void**)&z) == S_OK; if (z) z->Release(); x->Release(); y->Release(); z = nullptr;
        ok &= rig.apo->QueryInterface(__uuidof(IAudioProcessingObjectVBR), (void**)&z) == E_NOINTERFACE && !z && rig.outer.refs == 4;
        IClassFactory* fac; getClass(Ours, IID_IClassFactory, (void**)&fac);
        ok &= fac->CreateInstance(&rig.outer, __uuidof(IAudioProcessingObject), (void**)&z) == CLASS_E_NOAGGREGATION && !z;
        ok &= fac->CreateInstance(nullptr, __uuidof(IAudioProcessingObject), (void**)&z) == S_OK && z->Release() == 0; fac->Release();
        ok &= getClass(IID_IUnknown, IID_IClassFactory, (void**)&z) == CLASS_E_CLASSNOTAVAILABLE && canUnload() == S_FALSE;
        Check(ok, "aggregation, reference counts and refusals as COM wants them");
        ok = rig.conf->UnlockForProcess() == S_OK && rig.conf->UnlockForProcess() == APOERR_ALREADY_UNLOCKED && rig.Lock() == S_OK;
        APO_CONNECTION_DESCRIPTOR d = { APO_CONNECTION_BUFFER_TYPE_ALLOCATED, 0, 480, &i16, APO_CONNECTION_DESCRIPTOR_SIGNATURE }, *q = &d;
        rig.conf->UnlockForProcess();
        ok &= rig.conf->LockForProcess(1, &q, 1, &q) == APOERR_INVALID_CONNECTION_FORMAT && rig.conf->LockForProcess(2, &q, 1, &q) == APOERR_NUM_CONNECTIONS_INVALID && rig.conf->LockForProcess(1, nullptr, 1, &q) == E_POINTER;
        Sound s(960); rig.Lock(); rig.conf->UnlockForProcess(); APO_CONNECTION_PROPERTY e = { (UINT_PTR)s.data(), 480, BUFFER_VALID, 0 }, *pe = &e; rig.rt->APOProcess(1, &pe, 1, &pe); rig.Lock();
        Check(ok, "wrong locks refused, a block while unlocked is ignored");
    }
    Check(canUnload() == S_OK, "can be unloaded when nobody uses it");

    // Two outputs at once on two threads, each with its own settings, against each alone.
    Sound in(480000); for (float& v : in) v = Noise(0.6);
    Sound alone1, alone2, both1, both2;
    { Rig r(8, 48000, 2, 480, &p1); r.Quiet(0.1); alone1 = r.Play(in); } { Rig r(9, 48000, 2, 480, &p2); r.Quiet(0.1); alone2 = r.Play(in); }
    { thread t1([&] { Rig r(8, 48000, 2, 480, &p1); r.Quiet(0.1); both1 = r.Play(in); }), t2([&] { Rig r(9, 48000, 2, 480, &p2); r.Quiet(0.1); both2 = r.Play(in); }); t1.join(); t2.join(); }
    Check(alone1 == both1 && alone2 == both2 && alone1 != alone2, "two instances at once on two threads: the same as each alone, bit for bit");

    auto handles = [] { DWORD n = 0; GetProcessHandleCount(GetCurrentProcess(), &n); return n; };
    auto memory = [] { PROCESS_MEMORY_COUNTERS_EX m = {}; m.cb = sizeof m; GetProcessMemoryInfo(GetCurrentProcess(), (PROCESS_MEMORY_COUNTERS*)&m, sizeof m); return (long long)m.PrivateUsage / 1024; };
    Sound block(960);
    auto cycle = [&](int n) { Rig r(8, 48000, 2, 480, &p1); bool ok = true; for (int i = 0; i < n; i++) { r.Block(block.data(), block.data(), 480); ok &= !r.conf->UnlockForProcess() && !r.Lock(); } return ok; };
    auto births = [&](int n) { for (int i = 0; i < n; i++) { Rig r(8, 48000, 2, 480, &p1); r.Block(block.data(), block.data(), 480); } };
    cycle(1000); births(1000);                          // the C library and heap settle first
    DWORD h0 = handles(); long long m0 = memory();
    bool ok = cycle(1000); births(1000);
    DWORD h1 = handles(); long long m1 = memory();
#if __has_feature(address_sanitizer)
    m1 = m0;                                            // that checker keeps freed memory on purpose
#endif
    Check(ok && h1 == h0 && m1 - m0 < 64, "1000 locks and 1000 objects: handles %lu to %lu, memory %lld to %lld KB", h0, h1, m0, m1);
}

static void Speed() {
    SetPriorityClass(GetCurrentProcess(), HIGH_PRIORITY_CLASS); SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_TIME_CRITICAL);
    LARGE_INTEGER hz, t0, t1; QueryPerformanceFrequency(&hz);
    const Curve& c = Find(48000, 0);
    Sound in(960 * 100), out(960); for (float& v : in) v = Noise(0.9);
    for (int kind = 0; kind < 4; kind++) {
        Page page(10); page.Set(48000, c.f, 10, 1, true, Ceiling, kind < 2); Rig rig(10, 48000, 2, 480, &page); rig.Quiet(0.5);
        vector<double> us;
        for (int i = 0; i < 20000; i++) {
            if (kind == 1) page.Set(48000, Find(48000, i % 2).f, 10);           // always gliding
            QueryPerformanceCounter(&t0);
            rig.Block(&in[i % 100 * 960], out.data(), 480, kind == 3 ? BUFFER_SILENT : BUFFER_VALID);
            QueryPerformanceCounter(&t1);
            us.push_back((t1.QuadPart - t0.QuadPart) * 1e6 / hz.QuadPart);
        }
        double sum = 0; for (double v : us) sum += v; sort(us.begin(), us.end());
        const char* names[] = { "10 filters and limiter, cutting", "the same, gliding all the time", "off", "silence" };
        Check(sum / us.size() < 500, "10 ms block, %-32s average %6.2f us, 99.9%% under %6.2f, worst %6.2f: %.3f%% of one core", names[kind], sum / us.size(), us[us.size() * 999 / 1000], us.back(), sum / us.size() / 100);
    }
}

int main(int argc, char** argv) {
    if (argc < 3) return 1;
    const char* names[] = { "response", "untouched", "ceiling", "clicks", "shapes", "files", "life", "app", "fuzz0", "fuzz1", "fuzz2", "fuzz3", "speed" };
    if (argc == 3) {
        FILE* pipes[13];
        for (int i = 0; i < 13; i++) {                  // speed alone at the end, the rest side by side
            if (i == 12) for (int k = 0; k < 12; k++) {
                char line[600]; printf("%s\n", names[k]); while (fgets(line, sizeof line, pipes[k])) fputs(line, stdout);
                int code = _pclose(pipes[k]); if (code) { fails++; printf("  FAIL  part ended with %d\n", code); } fflush(stdout);
            }
            string cmd = string("\"\"") + argv[0] + "\" \"" + argv[1] + "\" \"" + argv[2] + "\" " + names[i] + " 2>&1\"";
            pipes[i] = _popen(cmd.c_str(), "r");
        }
        char line[600]; printf("speed\n"); while (fgets(line, sizeof line, pipes[12])) fputs(line, stdout);
        if (_pclose(pipes[12])) fails++;
        printf(fails ? "%d PARTS FAILED\n" : "ALL PASSED\n", fails);
        return fails;
    }
    HMODULE dll = LoadLibraryA(argv[1]);
    if (!dll) { printf("  FAIL  cannot load %s (%lu)\n", argv[1], GetLastError()); return 1; }
    getClass = (decltype(getClass))(void*)GetProcAddress(dll, "DllGetClassObject"); canUnload = (decltype(canUnload))(void*)GetProcAddress(dll, "DllCanUnloadNow");
    string part = argv[3], ref = argv[2];
    wchar_t full[MAX_PATH]; GetFullPathNameW(wstring(ref.begin(), ref.end()).c_str(), MAX_PATH, full, nullptr);
    folder = full; folder = folder.substr(0, folder.rfind(L'\\')) + L"\\data-" + wstring(part.begin(), part.end());
    CreateDirectoryW(folder.c_str(), 0); CreateDirectoryW((folder + L"\\Pregame").c_str(), 0);
    SetEnvironmentVariableW(L"ProgramData", folder.c_str());        // so the real settings files are never touched
    Load(argv[2]);
    if (part == "response") Response(); else if (part == "untouched") Untouched(); else if (part == "ceiling") CeilingHeld(); else if (part == "clicks") Clicks();
    else if (part == "shapes") Shapes(); else if (part == "files") Files(); else if (part == "life") Life(); else if (part == "app") App(wstring(full).substr(0, wcslen(full) - 3) + L"exe"); else if (part == "speed") Speed(); else Fuzz(part[4] - '0');
    Check(FreeLibrary(dll) && !GetModuleHandleA("RaveEq.dll"), "unloaded");
    return fails;
}
