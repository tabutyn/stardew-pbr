#import <UIKit/UIKit.h>
#import <Metal/Metal.h>
#import <QuartzCore/CAMetalLayer.h>

// The web view owns gestures. Present the same published triangles directly
// in its viewport during a drag, without round-tripping a color or depth plane.
@interface AtlasSurface : UIView
@property id<MTLCommandQueue> queue;
@property id<MTLRenderPipelineState> pipeline;
@property id<MTLDepthStencilState> test;
@property id<MTLTexture> depth;
@property id<MTLBuffer> vertices;
@property id<MTLBuffer> art;
@property NSUInteger count;
@property NSUInteger columns;
@property NSUInteger rows;
@end

@implementation AtlasSurface
+ (Class)layerClass { return CAMetalLayer.class; }
- (instancetype)init {
    self = [super initWithFrame:CGRectZero];
    if (!self) return nil;
    self.userInteractionEnabled = NO;
    self.hidden = YES;
    CAMetalLayer *layer = (CAMetalLayer *)self.layer;
    id<MTLDevice> gpu = MTLCreateSystemDefaultDevice();
    if (!gpu) return nil;
    layer.device = gpu;
    layer.pixelFormat = MTLPixelFormatBGRA8Unorm;
    layer.framebufferOnly = YES;
    _queue = [gpu newCommandQueue];
    NSString *source = @"#include <metal_stdlib>\nusing namespace metal;\n"
      "struct Vertex { packed_float3 p; uint ink; packed_float2 shift; float tone; };"
      "struct Camera { float4 x,y,z,options; };"
      "struct Varying { float4 position [[position]]; float2 uv; uint ink [[flat]]; float tone; };"
      "vertex Varying project(uint id [[vertex_id]], device const Vertex *v [[buffer(0)]],"
      " constant Camera &c [[buffer(1)]]) {"
      " float4 p=float4(float3(v[id].p),1);"
      " return {float4(dot(p,c.x),dot(p,c.y),dot(p,c.z),1),"
      " float2(p.x,p.y-p.z)+float2(v[id].shift),v[id].ink,v[id].tone}; }"
      "fragment float4 paint(Varying f [[stage_in]], device const uchar *rgb [[buffer(0)]],"
      " constant Camera &c [[buffer(1)]]) {"
      " if(c.options.z>0) return float4(float3(.91,.98,1.06)*f.tone,1);"
      " if(f.ink) return float4(float3(as_type<uchar4>(f.ink).rgb)/255.,1);"
      " uint2 uv=uint2(clamp(floor(f.uv),float2(0),c.options.xy-1));"
      " uint j=3*(uv.x+uv.y*uint(c.options.x));"
      " return float4(float3(rgb[j],rgb[j+1],rgb[j+2])/255.,1); }";
    NSError *error = nil;
    id<MTLLibrary> lib = [gpu newLibraryWithSource:source options:nil error:&error];
    if (!lib) { NSLog(@"Atlas Metal shader %@",error); return nil; }
    MTLRenderPipelineDescriptor *desc = [MTLRenderPipelineDescriptor new];
    desc.vertexFunction = [lib newFunctionWithName:@"project"];
    desc.fragmentFunction = [lib newFunctionWithName:@"paint"];
    desc.colorAttachments[0].pixelFormat = layer.pixelFormat;
    desc.depthAttachmentPixelFormat = MTLPixelFormatDepth32Float;
    _pipeline = [gpu newRenderPipelineStateWithDescriptor:desc error:&error];
    MTLDepthStencilDescriptor *d = [MTLDepthStencilDescriptor new];
    d.depthCompareFunction = MTLCompareFunctionGreaterEqual;
    d.depthWriteEnabled = YES;
    _test = [gpu newDepthStencilStateWithDescriptor:d];
    if (!_pipeline || !_test || !_queue) { NSLog(@"Atlas Metal pipeline %@",error); return nil; }
    return self;
}
@end

// The app has a single scene. Its WKWebView owns the overlay.
static __weak AtlasSurface *surface;
int atlas_setup(UIView *page) {
    AtlasSurface *s = [AtlasSurface new];
    if (!s) return 0;
    [page addSubview:s];
    surface = s;
    return 1;
}
void atlas_hide(void) { surface.hidden = YES; }
int atlas_upload(void *vertices, int count, void *rgb, int width, int height) {
    AtlasSurface *s = surface;
    id<MTLDevice> gpu = s.queue.device;
    s.vertices = [gpu newBufferWithBytes:vertices length:count*28 options:MTLResourceStorageModeShared];
    s.art = [gpu newBufferWithBytes:rgb length:3*width*height options:MTLResourceStorageModeShared];
    s.columns = width; s.rows = height; s.count = count;
    return s.vertices && s.art;
}
int atlas_present(float *camera, float x, float y, float width, float height) {
    AtlasSurface *s = surface;
    if (!s.vertices || !s.art || width < 1 || height < 1) return 0;
    CAMetalLayer *layer = (CAMetalLayer *)s.layer;
    CGFloat scale = MIN(s.traitCollection.displayScale,2048.0/MAX(width,height));
    CGSize size = CGSizeMake(round(width*scale),round(height*scale));
    s.frame = CGRectMake(x,y,width,height);
    if (!s.depth || !CGSizeEqualToSize(layer.drawableSize,size)) {
        layer.drawableSize = size;
        MTLTextureDescriptor *d = [MTLTextureDescriptor texture2DDescriptorWithPixelFormat:MTLPixelFormatDepth32Float
            width:size.width height:size.height mipmapped:NO];
        d.usage = MTLTextureUsageRenderTarget;
        d.storageMode = MTLStorageModePrivate;
        s.depth = [layer.device newTextureWithDescriptor:d];
    }
    if (!s.depth) return 0;
    id<CAMetalDrawable> target = [layer nextDrawable];
    if (!target) return 0;
    camera[12] = s.columns; camera[13] = s.rows;
    MTLRenderPassDescriptor *pass = [MTLRenderPassDescriptor renderPassDescriptor];
    pass.colorAttachments[0].texture = target.texture;
    pass.colorAttachments[0].loadAction = MTLLoadActionClear;
    pass.colorAttachments[0].clearColor = MTLClearColorMake(.09,.11,.135,1);
    pass.colorAttachments[0].storeAction = MTLStoreActionStore;
    pass.depthAttachment.texture = s.depth;
    pass.depthAttachment.loadAction = MTLLoadActionClear;
    pass.depthAttachment.clearDepth = 0;
    pass.depthAttachment.storeAction = MTLStoreActionDontCare;
    id<MTLCommandBuffer> cmd = [s.queue commandBuffer];
    id<MTLRenderCommandEncoder> enc = [cmd renderCommandEncoderWithDescriptor:pass];
    if (!enc) return 0;
    [enc setRenderPipelineState:s.pipeline];
    [enc setDepthStencilState:s.test];
    [enc setVertexBuffer:s.vertices offset:0 atIndex:0];
    [enc setVertexBytes:camera length:64 atIndex:1];
    [enc setFragmentBuffer:s.art offset:0 atIndex:0];
    [enc setFragmentBytes:camera length:64 atIndex:1];
    [enc drawPrimitives:MTLPrimitiveTypeTriangle vertexStart:0 vertexCount:s.count];
    [enc endEncoding];
    [cmd presentDrawable:target];
    [cmd commit];
    s.hidden = NO;
    return 1;
}
