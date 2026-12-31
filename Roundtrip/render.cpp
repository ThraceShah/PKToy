#include <algorithm>
#include <cmath>
#include <cstdint>
#include <vector>

// Orthographic, two-sided triangles. Inputs are already projected with a
// shared view matrix. Zero indicates background for silhouette comparison.
extern "C" void raster(const float *p, int count, int width, int height, uint8_t *out) {
    std::vector<float> depth(width*height, -INFINITY);
    for (int k=0;k<count;k++,p+=9) {
        const float ax=p[3]-p[0],ay=p[4]-p[1],az=p[5]-p[2];
        const float bx=p[6]-p[0],by=p[7]-p[1],bz=p[8]-p[2];
        const float nx=ay*bz-az*by,ny=az*bx-ax*bz,nz=ax*by-ay*bx;
        if (std::abs(nz)<1e-8f) continue;
        const float dot=(-.35f*nx-.55f*ny+.75f*nz)*std::copysign(1.f,nz);
        const int shade=std::clamp(int(95+145*dot/std::sqrt(nx*nx+ny*ny+nz*nz)),45,245);
        const int left=std::max(0,int(std::floor(std::min({p[0],p[3],p[6]}))));
        const int right=std::min(width-1,int(std::ceil(std::max({p[0],p[3],p[6]}))));
        const int top=std::max(0,int(std::floor(std::min({p[1],p[4],p[7]}))));
        const int bottom=std::min(height-1,int(std::ceil(std::max({p[1],p[4],p[7]}))));
        for(int y=top;y<=bottom;y++) for(int x=left;x<=right;x++) {
            float dx=x+.5f-p[0],dy=y+.5f-p[1];
            float a=(dx*by-dy*bx)/nz,b=(dy*ax-dx*ay)/nz;
            if (a<0 || b<0 || a+b>1) continue;
            float z=p[2]+a*az+b*bz;
            int i=y*width+x;
            if(z>depth[i]) {depth[i]=z;out[i]=shade;}
        }
    }
}
