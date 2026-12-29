// RaveEq.dll: equalizer, level and limiter for one output, run by Windows' own sound engine (audiodg.exe).
// CONTRACT.md is the agreement with the app. Filters as in Equalizer.cs, limiter ported from Limiter.cs.
// A fault here silences the whole PC, so: nothing in APOProcess allocates, waits, opens or logs, and the file is not trusted.
#include <windows.h>
#include <propsys.h>
#include <audioapotypes.h>
#include <xmmintrin.h>
#include <float.h>
#include <math.h>
#include <stddef.h>
#include <stdlib.h>
#include <algorithm>
using std::min;
using std::max;

// ---- Microsoft's sound add-on interfaces (audiomediatype.h, audioenginebaseapo.h), which the compiler's headers lack. HostTest uses the originals.
struct UNCOMPRESSEDAUDIOFORMAT { GUID type; DWORD channels, bytes, bits; float rate; DWORD mask; };
struct APO_CONNECTION_DESCRIPTOR { int type; UINT_PTR buffer; UINT32 maxFrames; struct IAudioMediaType* format; UINT32 signature; };
struct APO_REG_PROPERTIES { CLSID clsid; UINT32 flags; WCHAR name[256], copyright[256]; UINT32 major, minor, minIn, maxIn, minOut, maxOut, maxInstances, count; IID list[1]; };
struct APOInitSystemEffects { UINT32 size; CLSID clsid; IPropertyStore* endpoint; };      // the start, the same in versions 1, 2 and 3
struct Stamped { APO_CONNECTION_PROPERTY property; UINT64 time; };                        // APO_CONNECTION_PROPERTY_V2
static_assert(sizeof(UNCOMPRESSEDAUDIOFORMAT) == 36 && sizeof(APO_CONNECTION_DESCRIPTOR) == 40 && sizeof(APO_REG_PROPERTIES) == 1092
    && offsetof(APOInitSystemEffects, endpoint) == 24 && sizeof(APO_CONNECTION_PROPERTY) == 24 && sizeof(Stamped) == 32, "layout");

struct IAudioMediaType : IUnknown {
    STDMETHOD(IsCompressedFormat)(BOOL*) = 0;
    STDMETHOD(IsEqual)(IAudioMediaType*, DWORD*) = 0;
    STDMETHOD_(const WAVEFORMATEX*, GetAudioFormat)() = 0;
    STDMETHOD(GetUncompressedAudioFormat)(UNCOMPRESSEDAUDIOFORMAT*) = 0;
};
struct IAudioProcessingObject : IUnknown {
    STDMETHOD(Reset)() = 0;
    STDMETHOD(GetLatency)(HNSTIME*) = 0;
    STDMETHOD(GetRegistrationProperties)(APO_REG_PROPERTIES**) = 0;
    STDMETHOD(Initialize)(UINT32, BYTE*) = 0;
    STDMETHOD(IsInputFormatSupported)(IAudioMediaType*, IAudioMediaType*, IAudioMediaType**) = 0;
    STDMETHOD(IsOutputFormatSupported)(IAudioMediaType*, IAudioMediaType*, IAudioMediaType**) = 0;
    STDMETHOD(GetInputChannelCount)(UINT32*) = 0;
};
struct IAudioProcessingObjectRT : IUnknown {
    STDMETHOD_(void, APOProcess)(UINT32, APO_CONNECTION_PROPERTY**, UINT32, APO_CONNECTION_PROPERTY**) = 0;
    STDMETHOD_(UINT32, CalcInputFrames)(UINT32) = 0;
    STDMETHOD_(UINT32, CalcOutputFrames)(UINT32) = 0;
};
struct IAudioProcessingObjectConfiguration : IUnknown {
    STDMETHOD(LockForProcess)(UINT32, APO_CONNECTION_DESCRIPTOR**, UINT32, APO_CONNECTION_DESCRIPTOR**) = 0;
    STDMETHOD(UnlockForProcess)() = 0;
};
struct IAudioSystemEffects : IUnknown {};
__CRT_UUID_DECL(IAudioProcessingObject, 0xFD7F2B29, 0x24D0, 0x4B5C, 0xB1, 0x77, 0x59, 0x2C, 0x39, 0xF9, 0xCA, 0x10)
__CRT_UUID_DECL(IAudioProcessingObjectRT, 0x9E1D6A6D, 0xDDBC, 0x4E95, 0xA4, 0xC7, 0xAD, 0x64, 0xBA, 0x37, 0x84, 0x6C)
__CRT_UUID_DECL(IAudioProcessingObjectConfiguration, 0x0E5ED805, 0xABA6, 0x49C3, 0x8F, 0x9A, 0x2B, 0x8C, 0x88, 0x9C, 0x4F, 0xA8)
__CRT_UUID_DECL(IAudioSystemEffects, 0x5FA00F27, 0xADD6, 0x499A, 0x8A, 0x9D, 0x6B, 0x98, 0x52, 0x1F, 0xA7, 0x5B)

static const HRESULT AlreadyInitialized = 0x887D0001, NotInitialized = 0x887D0002, FormatNotSupported = 0x887D0003,
    AlreadyUnlocked = 0x887D0006, ConnectionsInvalid = 0x887D0007, ConnectionFormatInvalid = 0x887D0009, ApoLocked = 0x887D000A;
static const UINT32 StampedSignature = 0x41435032;      // 'ACP2'
static const CLSID ClassId = { 0x9144195B, 0x3B69, 0x44FE, { 0xB4, 0x3D, 0x63, 0x0A, 0x78, 0x32, 0xB7, 0x81 } };
static const GUID FloatSamples = { 3, 0, 0x10, { 0x80, 0, 0, 0xAA, 0, 0x38, 0x9B, 0x71 } };
static const PROPERTYKEY EndpointGuid = { { 0x1DA5D803, 0xD492, 0x4EDD, { 0x8C, 0x23, 0xE0, 0xC0, 0xFF, 0xEE, 0x7F, 0x0E } }, 4 };

static LONG alive;                                      // objects and factory references that keep the DLL loaded

// ---- The settings file
const UINT32 Bands = 10;
enum { Untouched, Working, WrongRate, Refused, Gone };

struct File {
    UINT32 magic, version, turn, beat, on, rate;
    float level;
    UINT32 limiter;
    float ceiling;
    UINT32 count, gap[6];
    double filters[Bands][5];                           // b0 b1 b2 a1 a2
    UINT32 gap2[12];
    UINT32 blocks, runsAt, channels, state;             // from here on written by us
    float reductionDb;
    UINT32 gap3[123];
};
static_assert(offsetof(File, filters) == 64 && offsetof(File, blocks) == 512 && sizeof(File) == 1024, "layout");

static UINT32 Load(const UINT32* p) { return __atomic_load_n(p, __ATOMIC_ACQUIRE); }

// Every comparison is written so that NaN fails it.
static UINT32 Judge(const File& f, UINT32 rate) {
    if (f.magic != 0x51455352 || f.version != 1 || f.on > 1) return Refused;
    if (!f.on) return Untouched;
    if (!(f.level >= 0 && f.level <= 1 && f.limiter <= 1 && f.ceiling >= 0.1f && f.ceiling <= 1 && f.count <= Bands)) return Refused;
    for (UINT32 j = 0; j < f.count; j++) {
        const double* c = f.filters[j];                 // the app's own limit of 24 dB per filter needs b up to 32
        if (!(fabs(c[0]) <= 100 && fabs(c[1]) <= 100 && fabs(c[2]) <= 100 && fabs(c[4]) < 1 && fabs(c[3]) < 1 + c[4])) return Refused;
    }
    return f.rate == rate ? Working : WrongRate;
}

// ---- The sound
struct Ramp {                                           // moves in a straight line and ends at exactly `to`
    double to, slope;                                   // slope: what is missing per frame still to go
    double At(double left) const { return to + slope * left; }
    void Head(double target, double left, double over) { slope = (At(left) - target) / over; to = target; }
};

struct Filter {
    Ramp c[5];                                          // b0 b1 b2 a1 a2
    bool ringing;
    // Zeros equal poles, at rest and no memory: the output is the input.
    bool Idle() const {
        return !ringing && c[0].to == 1 && c[1].to == c[3].to && c[2].to == c[4].to
            && !c[0].slope && !c[1].slope && !c[2].slope && !c[3].slope && !c[4].slope;
    }
};

struct Sound {                                          // one zeroed block of memory, made in LockForProcess, the arrays behind it
    size_t bytes;
    UINT32 rate, channels, maxFrames, glideFrames, glide;
    Filter filters[Bands];
    Ramp level, ceiling, mix;                           // mix: limiter 0 = off, 1 = on
    double* memory;                                     // per filter and channel, transposed direct form II
    // Limiter, names as in Limiter.cs
    UINT32 delayFrames, window, mask, holdFrames, delayPos, boxPos, head, tail, clock, hold;
    float *delay, *box, *minGain;
    UINT32* minAt;
    double fast, slowDown, slowUp, sum, env, slow;
    float lowest;                                       // smallest limiter gain in this block
    bool fresh;                                         // the limiter is as after Reset
    UINT32 empty;                                       // frames of pure silence that went into the delay line
    // Following the file
    File set;
    UINT32 seen, beat, quiet, verdict, state;
    bool started, moved;                                // the first beat read is only the starting point

    static Sound* Make(UINT32 rate, UINT32 channels, UINT32 maxFrames) {
        UINT32 delayFrames = (UINT32)(rate * 0.0015 + 0.5), size = 1;
        while (size <= delayFrames + 1) size *= 2;
        size_t doubles = (size_t)Bands * channels * 2, floats = (size_t)delayFrames * channels + delayFrames + 1 + 2 * size;
        size_t bytes = sizeof(Sound) + doubles * 8 + floats * 4;
        Sound* s = (Sound*)VirtualAlloc(nullptr, bytes, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
        if (!s) return nullptr;
        s->bytes = bytes; s->rate = rate; s->channels = channels; s->maxFrames = maxFrames;
        s->glideFrames = (UINT32)(0.030 * rate);
        s->memory = (double*)(s + 1);
        s->delay = (float*)(s->memory + doubles);
        s->box = s->delay + (size_t)delayFrames * channels;
        s->minGain = s->box + delayFrames + 1;
        s->minAt = (UINT32*)(s->minGain + size);
        s->delayFrames = delayFrames; s->window = delayFrames + 1; s->mask = size - 1;
        s->holdFrames = (UINT32)(rate * 0.020);
        s->fast = 1 - exp(-1 / (rate * 0.080));
        s->slowDown = 1 - exp(-1 / (rate * 0.400));
        s->slowUp = 1 - exp(-1 / (rate * 0.800));
        for (Filter& f : s->filters) f.c[0].to = 1;
        s->level.to = s->ceiling.to = 1;
        s->seen = 1;                                    // odd: no finished set has this turn
        s->ResetLimiter();
        return s;
    }

    void ResetLimiter() {
        for (UINT32 i = 0; i < window; i++) box[i] = 1;
        sum = window; env = slow = 1; lowest = 1;
        boxPos = head = tail = clock = hold = 0;
        fresh = true;
    }

    bool Ringing() const { for (const Filter& f : filters) if (f.ringing) return true; return false; }
    bool Idle() const {
        for (const Filter& f : filters) if (!f.Idle()) return false;
        return !glide && level.to == 1 && mix.to == 0;
    }

    // Null: untouched. A filter that goes away keeps its poles and moves its zeros onto them; one that is idle can take any poles unheard.
    void Aim(const File* s) {
        for (UINT32 j = 0; j < Bands; j++) {
            Filter& f = filters[j];
            const double* to = s && j < s->count ? s->filters[j] : nullptr;
            if (to && f.Idle()) { f.c[1].to = f.c[3].to = to[3]; f.c[2].to = f.c[4].to = to[4]; }
            double a1 = f.c[3].At(glide), a2 = f.c[4].At(glide), flat[5] = { 1, a1, a2, a1, a2 };
            for (int k = 0; k < 5; k++) f.c[k].Head((to ? to : flat)[k], glide, glideFrames);
        }
        level.Head(s ? s->level : 1, glide, glideFrames);
        if (s && s->limiter) {
            if (!mix.to && !mix.slope) ceiling = { s->ceiling, 0 };
            else ceiling.Head(s->ceiling, glide, glideFrames);
        }
        else ceiling.Head(ceiling.to, glide, glideFrames);
        mix.Head(s && s->limiter ? 1 : 0, glide, glideFrames);
        glide = glideFrames;
    }

    void Land() {
        for (Filter& f : filters) for (Ramp& r : f.c) r.slope = 0;
        level.slope = ceiling.slope = mix.slope = 0;
    }

    void Follow(const File* file, UINT32 frames) {
        UINT32 now = Load(&file->beat), limit = 3 * rate;
        if (!started) { beat = now; started = true; }
        if (now != beat) { beat = now; moved = true; quiet = 0; }
        else if (quiet < limit) quiet += frames;

        bool renewed = false;
        UINT32 turn = Load(&file->turn);
        if (!(turn & 1) && turn != seen) {
            File copy;
            memcpy(&copy, file, sizeof copy);
            __atomic_thread_fence(__ATOMIC_ACQUIRE);
            if (Load(&file->turn) == turn) { set = copy; seen = turn; verdict = Judge(set, rate); renewed = true; }
        }
        UINT32 next = verdict != Working || (moved && quiet < limit) ? verdict : quiet < limit ? Untouched : Gone;
        if (next == Working ? renewed || state != Working : state == Working) Aim(next == Working ? &set : nullptr);
        state = next;
    }

    template<bool Gliding> void Pass(UINT32 j, float* p, UINT32 frames, UINT32 glideLeft) {
        Filter& f = filters[j];
        f.ringing = false;
        for (UINT32 ch = 0; ch < channels; ch++) {
            double* m = memory + (j * channels + ch) * 2;
            double b0 = f.c[0].to, b1 = f.c[1].to, b2 = f.c[2].to, a1 = f.c[3].to, a2 = f.c[4].to, m1 = m[0], m2 = m[1], left = glideLeft;
            float* x = p + ch;
            for (UINT32 i = 0; i < frames; i++, x += channels) {
                if (Gliding) {
                    left--;
                    b0 = f.c[0].At(left); b1 = f.c[1].At(left); b2 = f.c[2].At(left); a1 = f.c[3].At(left); a2 = f.c[4].At(left);
                }
                double in = *x, out = b0 * in + m1;
                m1 = b1 * in - a1 * out + m2;
                m2 = b2 * in - a2 * out;
                *x = (float)out;
            }
            double size = fabs(m1) + fabs(m2);          // drops a dead tail, and a NaN or infinity that came in with the sound
            if (!(size > 1e-9 && size < 1e12)) m1 = m2 = 0;
            m[0] = m1; m[1] = m2;
            f.ringing |= m1 != 0 || m2 != 0;
        }
    }

    // NaN and infinity become 0, absurd levels are capped.
    static float Clean(float v) { return fabsf(v) <= 1000 ? v : !(fabsf(v) <= FLT_MAX) ? 0 : v > 0 ? 1000.0f : -1000.0f; }

    // In place. What comes out is what went in delayFrames ago, always, so that switching never shifts the sound.
    void Run(float* p, UINT32 frames) {
        if (Idle()) {
            if (!fresh) ResetLimiter();
            for (size_t i = 0, n = (size_t)frames * channels, len = (size_t)delayFrames * channels, at = (size_t)delayPos * channels; i < n; i++) {
                float held = delay[at];
                delay[at] = p[i];
                p[i] = held;
                if (++at == len) at = 0;
            }
            delayPos = (delayPos + frames) % delayFrames;
            return;
        }
        fresh = false;
        _mm_setcsr(0x9FC0);                             // numbers near zero are zero, they make filters very slow
        for (UINT32 done = 0, left = glide; done < frames;) {
            UINT32 n = min(frames - done, 256u);        // between clean-ups of the filter memory
            if (left) n = min(n, left);
            for (UINT32 j = 0; j < Bands; j++) {
                if (filters[j].Idle()) continue;
                if (left) Pass<true>(j, p + (size_t)done * channels, n, left);
                else Pass<false>(j, p + (size_t)done * channels, n, 0);
            }
            done += n;
            if (left) left -= n;
        }
        _mm_setcsr(0x1F80);                             // the limiter must let them through: bit for bit
        lowest = 1;
        for (UINT32 i = 0; i < frames; i++, p += channels) {
            double left = glide > i ? glide - i - 1 : 0;
            Limit(p, (float)level.At(left), (float)ceiling.At(left), (float)mix.At(left));
        }
        glide -= min(glide, frames);
        if (!glide) Land();
    }

    // One frame of Limiter.cs, with the level before it and any number of channels.
    void Limit(float* p, float volume, float top, float on) {
        float peak = 0, aim = top * 0.9999f;            // a hair under, so float rounding cannot reach the clamp
        for (UINT32 c = 0; c < channels; c++) {
            p[c] = Clean(p[c] * volume);
            peak = max(peak, fabsf(p[c]));
        }
        float need = peak > aim ? aim / peak : 1;

        // Lowest needed gain of the last `window` frames (the clock may wrap, differences stay right).
        while (tail != head && minGain[(tail - 1) & mask] >= need) tail--;
        minGain[tail & mask] = need;
        minAt[tail & mask] = clock;
        tail++;
        if (clock - minAt[head & mask] >= window) head++;
        clock++;
        double least = minGain[head & mask];

        if (least <= env) { env = least; hold = holdFrames; }
        else if (hold > 0) hold--;
        else {
            env += (1 - env) * fast;
            if (env > 0.9999) env = 1;
            if (env > least) env = least;
        }
        slow += (env - slow) * (env < slow ? slowDown : slowUp);
        if (slow > 0.9999) slow = 1;

        // Stored as float so the running sum in double stays exact and can never drift.
        float released = (float)min(env, slow);
        sum += (double)released - box[boxPos];
        box[boxPos] = released;
        if (++boxPos == window) boxPos = 0;
        float g = (float)(sum / window), gain = on >= 1 ? g : 1 - on * (1 - g);
        lowest = min(lowest, gain);

        float* held = delay + (size_t)delayPos * channels;
        for (UINT32 c = 0; c < channels; c++) {
            float out = held[c] * gain;
            held[c] = p[c];
            if (on >= 1) out = out > top ? top : out < -top ? -top : out;
            p[c] = out;
        }
        if (++delayPos == delayFrames) delayPos = 0;
    }
};

// ---- The COM object. Windows may wrap it in an outer object (aggregation): then every interface but `inner` belongs to the outer one.
class RaveEq final : public IAudioProcessingObject, public IAudioProcessingObjectRT, public IAudioProcessingObjectConfiguration, public IAudioSystemEffects {
public:
    struct Inner : IUnknown {
        RaveEq* self;
        LONG references;
        STDMETHODIMP QueryInterface(REFIID id, void** out) override { return self->Find(id, out); }
        STDMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&references); }
        STDMETHODIMP_(ULONG) Release() override {
            LONG left = InterlockedDecrement(&references);
            if (!left) delete self;
            return left;
        }
    } inner;

    explicit RaveEq(IUnknown* wrapper) : outer(wrapper ? wrapper : &inner) {
        inner.self = this;
        inner.references = 1;
        InterlockedIncrement(&alive);
    }
    ~RaveEq() { Close(); InterlockedDecrement(&alive); }
    static void* operator new(size_t size) noexcept { return malloc(size); }
    static void operator delete(void* p) { free(p); }

    STDMETHODIMP QueryInterface(REFIID id, void** out) override { return outer->QueryInterface(id, out); }
    STDMETHODIMP_(ULONG) AddRef() override { return outer->AddRef(); }
    STDMETHODIMP_(ULONG) Release() override { return outer->Release(); }

    STDMETHODIMP Reset() override { return S_OK; }      // LockForProcess starts from nothing every time

    STDMETHODIMP GetLatency(HNSTIME* time) override {
        if (!time) return E_POINTER;
        *time = sound ? (HNSTIME)(sound->delayFrames * 1e7 / sound->rate + 0.5) : 15000;
        return S_OK;
    }

    STDMETHODIMP GetRegistrationProperties(APO_REG_PROPERTIES** out) override {
        if (!out) return E_POINTER;
        *out = (APO_REG_PROPERTIES*)CoTaskMemAlloc(sizeof(APO_REG_PROPERTIES));
        if (!*out) return E_OUTOFMEMORY;
        // 15: may work in place; channels, rate and sample size stay the same
        **out = { ClassId, 15, L"Pregame Equalizer", L"Pregame", 1, 0, 1, 1, 1, 1, 0xFFFFFFFF, 1, { __uuidof(IAudioProcessingObject) } };
        return S_OK;
    }

    // An output we cannot name is no error: errors make Windows switch all effects off, untouched sound does no harm.
    STDMETHODIMP Initialize(UINT32 size, BYTE* data) override {
        if (initialized) return AlreadyInitialized;
        if (!data != !size) return data ? E_INVALIDARG : E_POINTER;
        if (size && size < sizeof(APOInitSystemEffects)) return E_INVALIDARG;
        initialized = true;
        IPropertyStore* endpoint = size ? ((APOInitSystemEffects*)data)->endpoint : nullptr;
        PROPVARIANT value = {};
        GUID id;
        if (endpoint && SUCCEEDED(endpoint->GetValue(EndpointGuid, &value)) && value.vt == VT_LPWSTR && value.pwszVal
            && SUCCEEDED(IIDFromString(value.pwszVal, &id))) {
            WCHAR text[40];                             // written anew from the number, so nothing else can get into the path
            StringFromGUID2(id, text, 40);
            DWORD length = GetEnvironmentVariableW(L"ProgramData", path, 200);
            if (!length || length >= 200) wcscpy(path, L"C:\\ProgramData");
            wcscat(path, L"\\Pregame\\eq-");
            wcscat(path, text);
            wcscat(path, L".bin");
        }
        PropVariantClear(&value);
        return S_OK;
    }

    STDMETHODIMP IsInputFormatSupported(IAudioMediaType* opposite, IAudioMediaType* wanted, IAudioMediaType** answer) override { return Accepts(opposite, wanted, answer); }
    STDMETHODIMP IsOutputFormatSupported(IAudioMediaType* opposite, IAudioMediaType* wanted, IAudioMediaType** answer) override { return Accepts(opposite, wanted, answer); }

    STDMETHODIMP GetInputChannelCount(UINT32* count) override {
        if (!count) return E_POINTER;
        if (!sound) return NotInitialized;
        *count = sound->channels;
        return S_OK;
    }

    STDMETHODIMP LockForProcess(UINT32 ins, APO_CONNECTION_DESCRIPTOR** in, UINT32 outs, APO_CONNECTION_DESCRIPTOR** out) override {
        if (sound) return ApoLocked;
        if (!initialized) return NotInitialized;
        if (ins != 1 || outs != 1) return ConnectionsInvalid;
        if (!in || !out || !in[0] || !out[0] || !in[0]->format || !out[0]->format) return E_POINTER;
        UNCOMPRESSEDAUDIOFORMAT a, b;
        if (!Good(in[0]->format, a) || !Good(out[0]->format, b) || a.channels != b.channels || a.rate != b.rate) return ConnectionFormatInvalid;
        const UINT32 most = in[0]->maxFrames, mostOut = out[0]->maxFrames;     // 0: no limit
        sound = Sound::Make((UINT32)(a.rate + 0.5f), a.channels, min(most ? most : ~0u, mostOut ? mostOut : ~0u));
        if (!sound) return E_OUTOFMEMORY;
        broken = false;
        Open();
        VirtualLock(sound, sound->bytes);               // best effort, and after the settings page
        return S_OK;
    }

    STDMETHODIMP UnlockForProcess() override {
        if (!sound) return AlreadyUnlocked;
        Close();
        return S_OK;
    }

    STDMETHODIMP_(UINT32) CalcInputFrames(UINT32 frames) override { return frames; }
    STDMETHODIMP_(UINT32) CalcOutputFrames(UINT32 frames) override { return frames; }

    // The last safety net: whatever faults in here (the disk under the mapped file, a bug), the sound goes on without us.
    STDMETHODIMP_(void) APOProcess(UINT32 ins, APO_CONNECTION_PROPERTY** in, UINT32 outs, APO_CONNECTION_PROPERTY** out) override {
        if (!sound || !ins || !outs || !in || !out || !in[0] || !out[0]) return;
        UINT32 mode = _mm_getcsr();
        _mm_setcsr(0x1F80);                             // the normal mode, without traps
        __try { Block(*in[0], *out[0]); }
        __except (EXCEPTION_EXECUTE_HANDLER) { broken = true; }
        _mm_setcsr(mode);
    }

private:
    IUnknown* outer;
    Sound* sound = nullptr;                             // there while locked
    File* file = nullptr;                               // the mapped settings, or null: untouched
    bool initialized = false, broken = false;
    WCHAR path[260] = {};

    HRESULT Find(REFIID id, void** out) {
        if (!out) return E_POINTER;
        *out = id == __uuidof(IUnknown) ? (void*)&inner
            : id == __uuidof(IAudioProcessingObject) ? (void*)static_cast<IAudioProcessingObject*>(this)
            : id == __uuidof(IAudioProcessingObjectRT) ? (void*)static_cast<IAudioProcessingObjectRT*>(this)
            : id == __uuidof(IAudioProcessingObjectConfiguration) ? (void*)static_cast<IAudioProcessingObjectConfiguration*>(this)
            : id == __uuidof(IAudioSystemEffects) ? (void*)static_cast<IAudioSystemEffects*>(this) : nullptr;
        if (!*out) return E_NOINTERFACE;
        ((IUnknown*)*out)->AddRef();
        return S_OK;
    }

    static bool Good(IAudioMediaType* type, UNCOMPRESSEDAUDIOFORMAT& f) {
        return SUCCEEDED(type->GetUncompressedAudioFormat(&f)) && f.type == FloatSamples && f.bytes == 4 && f.bits == 32
            && f.channels >= 1 && f.channels <= 4096 && f.rate >= 1000 && f.rate <= 768000;
    }

    static HRESULT Accepts(IAudioMediaType* opposite, IAudioMediaType* wanted, IAudioMediaType** answer) {
        if (!wanted || !answer) return E_POINTER;
        UNCOMPRESSEDAUDIOFORMAT w, o;
        bool fits = Good(wanted, w);
        if (opposite) {
            if (!Good(opposite, o)) return FormatNotSupported;
            fits = fits && w.channels == o.channels && w.rate == o.rate;
        }
        if (!fits && !opposite) return FormatNotSupported;
        *answer = fits ? wanted : opposite;             // not this one, but the same as on the other side
        (*answer)->AddRef();
        return fits ? S_OK : S_FALSE;
    }

    // Leaves `file` null when anything is not as it should be. The mapping lives on without the handles, and keeps the file from shrinking.
    void Open() {
        const DWORD share = FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE;
        HANDLE h = CreateFileW(path, GENERIC_READ | GENERIC_WRITE, share, nullptr, OPEN_EXISTING, FILE_FLAG_OPEN_REPARSE_POINT, nullptr);
        if (h == INVALID_HANDLE_VALUE) return;
        LARGE_INTEGER size;
        if (GetFileSizeEx(h, &size) && size.QuadPart == sizeof(File)) {
            HANDLE map = CreateFileMappingW(h, nullptr, PAGE_READWRITE, 0, 0, nullptr);
            if (map) {
                file = (File*)MapViewOfFile(map, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, 0);
                CloseHandle(map);
            }
        }
        CloseHandle(h);
        if (file) VirtualLock(file, sizeof(File));      // best effort: in constant use, the page stays in memory anyway
    }

    void Close() {
        if (file) UnmapViewOfFile(file);
        if (sound) VirtualFree(sound, 0, MEM_RELEASE);
        file = nullptr;
        sound = nullptr;
    }

    void Block(APO_CONNECTION_PROPERTY& in, APO_CONNECTION_PROPERTY& out) {
        Sound& s = *sound;
        UINT32 frames = min(in.u32ValidFrameCount, s.maxFrames);
        APO_BUFFER_FLAGS flags = in.u32BufferFlags;
        float *from = (float*)in.pBuffer, *to = (float*)out.pBuffer;
        size_t bytes = (size_t)frames * s.channels * 4;
        if (in.u32Signature == StampedSignature && out.u32Signature == StampedSignature) ((Stamped&)out).time = ((Stamped&)in).time;
        out.u32ValidFrameCount = frames;
        out.u32BufferFlags = flags;
        if (!frames || !from || !to || (flags != BUFFER_VALID && flags != BUFFER_SILENT)) return;

        bool silent = flags == BUFFER_SILENT;           // then the buffer may hold rubbish
        if (silent) memset(to, 0, bytes);
        else if (to != from) memmove(to, from, bytes);
        if (broken) return;

        if (file) s.Follow(file, frames);
        if (!silent || s.Ringing() || s.glide || s.env < 1 || s.slow < 1) s.empty = 0;
        if (s.empty < s.window) {                       // rests once the delay line and the limiter's average are flushed
            s.empty += silent ? min(frames, s.window) : 0;
            s.Run(to, frames);
            out.u32BufferFlags = BUFFER_VALID;
        }
        else s.lowest = 1;
        if (file) {
            file->runsAt = s.rate;
            file->channels = s.channels;
            file->state = s.state;
            file->reductionDb = s.lowest < 1 ? (float)(-20 * log10(s.lowest)) : 0;
            __atomic_store_n(&file->blocks, file->blocks + 1, __ATOMIC_RELEASE);
        }
    }
};

struct Factory : IClassFactory {
    STDMETHODIMP QueryInterface(REFIID id, void** out) override {
        if (!out) return E_POINTER;
        *out = id == __uuidof(IUnknown) || id == __uuidof(IClassFactory) ? this : nullptr;
        if (!*out) return E_NOINTERFACE;
        AddRef();
        return S_OK;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&alive); }
    STDMETHODIMP_(ULONG) Release() override { return InterlockedDecrement(&alive); }
    STDMETHODIMP LockServer(BOOL lock) override { lock ? AddRef() : Release(); return S_OK; }
    STDMETHODIMP CreateInstance(IUnknown* outer, REFIID id, void** out) override {
        if (!out) return E_POINTER;
        *out = nullptr;
        if (outer && id != __uuidof(IUnknown)) return CLASS_E_NOAGGREGATION;
        RaveEq* made = new RaveEq(outer);
        if (!made) return E_OUTOFMEMORY;
        HRESULT result = made->inner.QueryInterface(id, out);
        made->inner.Release();
        return result;
    }
};
static Factory factory;

extern "C" __declspec(dllexport) HRESULT WINAPI DllGetClassObject(REFCLSID clsid, REFIID id, void** out) {
    if (!out) return E_POINTER;
    *out = nullptr;
    return clsid == ClassId ? factory.QueryInterface(id, out) : CLASS_E_CLASSNOTAVAILABLE;
}

extern "C" __declspec(dllexport) HRESULT WINAPI DllCanUnloadNow() { return alive ? S_FALSE : S_OK; }
