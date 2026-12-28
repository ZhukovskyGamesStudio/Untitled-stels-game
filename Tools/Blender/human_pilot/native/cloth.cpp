// Cloth for the wardrobe's garments (sew.py): extended position based dynamics in small steps, one garment at a time.
// Lengths come from the pattern (they grow into it from the lengths the cloth is laid with, so it gathers instead of bursting),
// bending is by the angle between neighbouring faces in real units (N·m, whatever the mesh's fineness), the wearer is a grid of
// distances, and the cloth keeps its thickness off itself.
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <vector>

struct V { float x, y, z; };
static inline V operator+(V a, V b) { return {a.x + b.x, a.y + b.y, a.z + b.z}; }
static inline V operator-(V a, V b) { return {a.x - b.x, a.y - b.y, a.z - b.z}; }
static inline V operator*(V a, float s) { return {a.x * s, a.y * s, a.z * s}; }
static inline float dot(V a, V b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
static inline V cross(V a, V b) { return {a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x}; }
static inline float len(V a) { return std::sqrt(dot(a, a)); }

struct Grid
{
    const float* a; int nx, ny, nz; float x0, y0, z0, h;
    float at(int i, int j, int k) const { return a[(size_t(i) * ny + j) * nz + k]; }
    float read(V p) const
    {
        float x = std::min(std::max((p.x - x0) / h, 0.f), nx - 1.001f), y = std::min(std::max((p.y - y0) / h, 0.f), ny - 1.001f), z = std::min(std::max((p.z - z0) / h, 0.f), nz - 1.001f);
        int i = int(x), j = int(y), k = int(z);
        float u = x - i, v = y - j, w = z - k;
        float c00 = at(i, j, k) * (1 - w) + at(i, j, k + 1) * w, c01 = at(i, j + 1, k) * (1 - w) + at(i, j + 1, k + 1) * w;
        float c10 = at(i + 1, j, k) * (1 - w) + at(i + 1, j, k + 1) * w, c11 = at(i + 1, j + 1, k) * (1 - w) + at(i + 1, j + 1, k + 1) * w;
        return (c00 * (1 - v) + c01 * v) * (1 - u) + (c10 * (1 - v) + c11 * v) * u;
    }
    V out(V p) const
    {
        const float e = h * 0.8f;
        V g{read({p.x + e, p.y, p.z}) - read({p.x - e, p.y, p.z}), read({p.x, p.y + e, p.z}) - read({p.x, p.y - e, p.z}), read({p.x, p.y, p.z + e}) - read({p.x, p.y, p.z - e})};
        float l = len(g);
        return l > 1e-9f ? g * (1 / l) : V{0, 0, 1};
    }
};

extern "C" __declspec(dllexport) int drape(
    int n, float* pos, const float* mass,                                                // mass 0: held where it is
    int ne, const int32_t* edge, const float* laid, const float* sewn, const float* give, // lengths as laid / as sewn, compliance (m/N)
    int nh, const int32_t* hinge, const float* stiff,                                     // the shared edge's two vertices, the two opposite; N·m by angle
    const float* grid, const int32_t* size, const float* origin, float cell,
    float gap, float thick, float grip, float drag, float seconds, float grow, int steps_per_second, float* moved)
{
    const Grid body{grid, size[0], size[1], size[2], origin[0], origin[1], origin[2], cell};
    std::vector<V> x(n), p(n), v(n, V{0, 0, 0}), first(n);
    std::vector<float> w(n);
    for (int i = 0; i < n; i++)
    {
        x[i] = first[i] = {pos[3 * i], pos[3 * i + 1], pos[3 * i + 2]};
        w[i] = mass[i] > 0 ? 1.f / mass[i] : 0.f;
    }
    const float dt = 1.f / steps_per_second;
    const int steps = int(seconds * steps_per_second);
    const float most = 0.35f * thick / dt;                                                // no vertex jumps over another in one step
    std::vector<std::pair<int, int>> near_;
    std::vector<uint32_t> head;
    std::vector<int> cellOf(n), order(n);
    const int every = 8;                                                                  // … nor between two searches for neighbours
    float gone = 0;
    auto pairs = [&]()
    {
        near_.clear();
        const float r = thick * 1.7f;
        const uint32_t H = 1u << 18;
        auto key = [&](int a, int b, int c) { return (uint32_t(a * 73856093) ^ uint32_t(b * 19349663) ^ uint32_t(c * 83492791)) & (H - 1); };
        head.assign(H + 1, 0);
        std::vector<uint32_t> k(n);
        for (int i = 0; i < n; i++) { k[i] = key(int(std::floor(x[i].x / r)), int(std::floor(x[i].y / r)), int(std::floor(x[i].z / r))); head[k[i] + 1]++; }
        for (uint32_t i = 0; i < H; i++) head[i + 1] += head[i];
        std::vector<uint32_t> fill(head.begin(), head.end() - 1);
        for (int i = 0; i < n; i++) order[fill[k[i]]++] = i;
        for (int i = 0; i < n; i++)
        {
            int a = int(std::floor(x[i].x / r)), b = int(std::floor(x[i].y / r)), c = int(std::floor(x[i].z / r));
            uint32_t seen[27]; int ns = 0;
            for (int da = -1; da <= 1; da++) for (int db = -1; db <= 1; db++) for (int dc = -1; dc <= 1; dc++)
            {
                uint32_t q = key(a + da, b + db, c + dc);
                bool had = false;
                for (int s = 0; s < ns; s++) had |= seen[s] == q;
                if (had) continue;
                seen[ns++] = q;
                for (uint32_t s = head[q]; s < head[q + 1]; s++)
                {
                    int j = order[s];
                    if (j <= i || w[i] + w[j] == 0) continue;
                    V d = x[j] - x[i];
                    if (dot(d, d) < r * r) near_.push_back({i, j});
                }
            }
        }
    };
    for (int s = 0; s < steps; s++)
    {
        const float t = float(s) / steps_per_second, grown = grow > 0 ? std::min(1.f, t / grow) : 1.f;
        if (s % every == 0 || gone > 0.35f * thick) { pairs(); gone = 0; }
        float far = 0;
        for (int i = 0; i < n; i++)
        {
            p[i] = x[i];
            if (w[i] == 0) continue;
            v[i].z -= 9.81f * dt;
            v[i] = v[i] * (1 - drag * dt);
            float l = len(v[i]);
            if (l > most) v[i] = v[i] * (most / l);
            x[i] = x[i] + v[i] * dt;
        }
        for (int e = 0; e < ne; e++)
        {
            int a = edge[2 * e], b = edge[2 * e + 1];
            float ws = w[a] + w[b];
            if (ws == 0) continue;
            V d = x[b] - x[a];
            float l = len(d);
            if (l < 1e-8f) continue;
            float rest = laid[e] + (sewn[e] - laid[e]) * grown;
            V c = d * ((l - rest) / (l * (ws + give[e] / (dt * dt))));
            x[a] = x[a] + c * w[a];
            x[b] = x[b] - c * w[b];
        }
        for (int h = 0; h < nh; h++)
        {
            const int i2 = hinge[4 * h], i3 = hinge[4 * h + 1], i0 = hinge[4 * h + 2], i1 = hinge[4 * h + 3];
            V p0 = x[i0], p1 = x[i1], p2 = x[i2], p3 = x[i3], e = p3 - p2;
            float el = len(e);
            if (el < 1e-7f) continue;
            V n1 = cross(p2 - p0, p3 - p0), n2 = cross(p3 - p1, p2 - p1);
            float s1 = dot(n1, n1), s2 = dot(n2, n2);
            if (s1 < 1e-18f || s2 < 1e-18f) continue;
            n1 = n1 * (1 / s1); n2 = n2 * (1 / s2);
            V d0 = n1 * el, d1 = n2 * el;
            V d2 = n1 * (dot(p0 - p3, e) / el) + n2 * (dot(p1 - p3, e) / el);
            V d3 = n1 * (dot(p2 - p0, e) / el) + n2 * (dot(p2 - p1, e) / el);
            float c = std::min(1.f, std::max(-1.f, dot(n1, n2) * std::sqrt(s1) * std::sqrt(s2)));
            float angle = std::acos(c);
            if (angle < 1e-4f) continue;
            float sum = w[i0] * dot(d0, d0) + w[i1] * dot(d1, d1) + w[i2] * dot(d2, d2) + w[i3] * dot(d3, d3);
            if (sum <= 0) continue;
            float k = angle / (sum + 1.f / (stiff[h] * dt * dt));
            if (dot(cross(n1, n2), e) > 0) k = -k;
            x[i0] = p0 - d0 * (w[i0] * k); x[i1] = p1 - d1 * (w[i1] * k); x[i2] = p2 - d2 * (w[i2] * k); x[i3] = p3 - d3 * (w[i3] * k);
        }
        for (auto& q : near_)
        {
            const int a = q.first, b = q.second;
            V d = x[b] - x[a];
            float l2 = dot(d, d);
            V f = first[b] - first[a];
            float want = std::min(thick, 0.92f * len(f));                                  // (neighbours lie as near as they were cut)
            if (l2 >= want * want || l2 < 1e-14f) continue;
            float l = std::sqrt(l2), ws = w[a] + w[b];
            V c = d * ((l - want) / (l * ws) * 0.8f);
            x[a] = x[a] + c * w[a];
            x[b] = x[b] - c * w[b];
            V va = x[a] - p[a], vb = x[b] - p[b], m = (va - vb) * (0.12f / ws);            // it rubs on itself
            x[a] = x[a] - m * w[a];
            x[b] = x[b] + m * w[b];
        }
        for (int i = 0; i < n; i++)
        {
            if (w[i] == 0) continue;
            float d = body.read(x[i]) - gap;
            if (d < 0)
            {
                V g = body.out(x[i]);
                x[i] = x[i] - g * d;
                V m = x[i] - p[i];
                V along = m - g * dot(m, g);
                float l = len(along);
                if (l > 1e-9f) x[i] = x[i] - along * std::min(1.f, grip * -d / l + 0.02f);
            }
            v[i] = (x[i] - p[i]) * (1 / dt);
            far = std::max(far, len(x[i] - p[i]));
        }
        gone += far;
    }
    double sum = 0;
    int loose = 0;
    for (int i = 0; i < n; i++)
    {
        if (w[i] > 0) { sum += len(v[i]); loose++; }
        pos[3 * i] = x[i].x; pos[3 * i + 1] = x[i].y; pos[3 * i + 2] = x[i].z;
    }
    *moved = float(sum / std::max(loose, 1));
    return int(near_.size());
}
