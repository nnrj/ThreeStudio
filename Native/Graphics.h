#pragma once

namespace graphics {
struct Point { float x, y, z; };
struct Edge { int a, b; };
struct Triangle { int a, b, c; unsigned rgb; };
struct Mesh {
    std::vector<Point> points;
    std::vector<Edge> edges;
    std::vector<Triangle> faces;
    float yaw = .45f, pitch = .38f, zoom = 1;
    void reset() { yaw = .45f; pitch = .38f; zoom = 1; }
};

static unsigned shade(unsigned color, float light) {
    auto channel = [&](unsigned shift) { return (unsigned)(((color >> shift) & 255) * light) << shift; };
    return channel(16) | channel(8) | channel(0);
}

// Orthographic projection. The software depth buffer keeps intersecting
// triangles in the correct order, including when the user rotates the model.
inline void render(HDC dc, int width, int height, const Mesh &model, int mode) {
    if (width < 1 || height < 1 || model.points.empty()) return;
    const float cs = cosf(model.yaw), sn = sinf(model.yaw);
    const float ct = cosf(model.pitch), st = sinf(model.pitch);
    const float scale = .32f * (float)std::min(width,height) * model.zoom;
    std::vector<Point> points;
    points.reserve(model.points.size());
    for (auto p : model.points) {
        float x = p.x*cs-p.z*sn, z = p.x*sn+p.z*cs;
        points.push_back({width*.5f+x*scale, height*.5f-(p.y*ct+z*st)*scale, (z*ct-p.y*st)*scale});
    }
    if (mode != 0 && !model.faces.empty()) {
        // Bound temporary storage on large and high-DPI monitors.
        float ratio = std::min(1.f, 1600.f/(float)std::max(width,height));
        int w = std::max(1,(int)roundf(width*ratio)), h = std::max(1,(int)roundf(height*ratio));
        std::vector<unsigned> pixels((size_t)w*h,0xf7f9fc);
        std::vector<float> depth((size_t)w*h,-1.e30f);
        auto scaled = [ratio](Point p) { return Point{p.x*ratio,p.y*ratio,p.z*ratio}; };
        for (const auto &f : model.faces) {
            auto a = scaled(points[f.a]), b = scaled(points[f.b]), c = scaled(points[f.c]);
            const float bx = b.x-a.x, by = b.y-a.y, bz = b.z-a.z;
            const float cx = c.x-a.x, cy = c.y-a.y, cz = c.z-a.z;
            float nx = by*cz-bz*cy, ny = bz*cx-bx*cz, nz = bx*cy-by*cx;
            if (fabsf(nz) < .0001f) continue;
            float inv = 1.f/nz;
            float lit = fabsf(-.35f*nx-.57f*ny+.74f*nz) / sqrtf(nx*nx+ny*ny+nz*nz);
            unsigned color = shade(f.rgb,.32f+.68f*std::min(1.f,lit));
            int left = std::max(0,(int)floorf(std::min({a.x,b.x,c.x})));
            int top = std::max(0,(int)floorf(std::min({a.y,b.y,c.y})));
            int right = std::min(w,(int)ceilf(std::max({a.x,b.x,c.x})));
            int bottom = std::min(h,(int)ceilf(std::max({a.y,b.y,c.y})));
            for (int y = top; y < bottom; ++y) {
                float dx = left+.5f-a.x, dy = y+.5f-a.y;
                float u = (dx*cy-dy*cx)*inv, v = (dy*bx-dx*by)*inv;
                for (int x = left; x < right; ++x, u += cy*inv, v -= by*inv) {
                    if (u < -.00001f || v < -.00001f || u+v > 1.00001f) continue;
                    float z = a.z+bz*u+cz*v;
                    int i = y*w+x;
                    if (z > depth[i]) { depth[i] = z; pixels[i] = color; }
                }
            }
        }
        BITMAPINFO info{};
        auto &header = info.bmiHeader;
        header.biSize = sizeof(header);
        header.biWidth = w;
        header.biHeight = -h;
        header.biPlanes = 1;
        header.biBitCount = 32;
        header.biCompression = BI_RGB;
        StretchDIBits(dc,0,0,width,height,0,0,w,h,pixels.data(),&info,DIB_RGB_COLORS,SRCCOPY);
        if (mode == 1) return;
    }
    SetDCPenColor(dc,mode == 0 ? RGB(25,105,185) : RGB(33,58,88));
    for (const auto &edge : model.edges) {
        auto a = points[edge.a], b = points[edge.b];
        MoveToEx(dc,(int)a.x,(int)a.y,nullptr);
        LineTo(dc,(int)b.x,(int)b.y);
    }
}
}
