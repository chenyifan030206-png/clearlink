#include "clearlink/feedback.h"
#include <cstdio>
#include <cstdlib>
#include <algorithm>
int main(){
    auto s=cl_create(11);
    if (!cl_bind(s,11,1,1) || !cl_consent(s,11,2,1,1,1)) return 1;
    cl_feedback f{sizeof(cl_feedback),1,11,0,62500,500,0,100,0,200,0,0,0,0};
    puts("tick,capacity_kbps,adaptive_kbps,fixed_kbps,queue_ms,bulk");
    unsigned rate=1000;
    for(unsigned capacity: {2000u,5000u,20000u,5000u,2000u}){
        for(int n=0;n<150;++n){
            ++f.sequence;
            f.received_bytes=std::min(rate,capacity)*500/8;
            f.send_ms=rate>capacity ? int(500ull*(rate-capacity)/capacity) : 0;
            rate=cl_budget(s,&f,capacity);
            if(rate>capacity || !rate || (f.send_ms>=80 && cl_bulk_ready(s))) return 2;
            std::printf("%u,%u,%u,1000,%d,%d\n",unsigned(f.sequence),capacity,rate,f.send_ms,cl_bulk_ready(s));
        }
    }
    if(cl_budget(s,&f,2000)>1000 || cl_bulk_ready(s)) return 3;
    f.epoch=10;
    ++f.sequence;
    if(cl_budget(s,&f,2000)>1000 || cl_bulk_ready(s)) return 4;
    f.epoch=11; f.jitter_us=-1;
    if(cl_budget(s,&f,2000)>1000 || cl_bulk_ready(s)) return 5;
    if(cl_budget(s,nullptr,0) || cl_bulk_ready(s)) return 6;
    cl_revoke(s);
    if(cl_budget(s,&f,1000)) return 7;
    cl_destroy(s);
}
