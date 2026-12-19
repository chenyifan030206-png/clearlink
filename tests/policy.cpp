#include "policy.h"
#include <cstdlib>
#include <cstdio>
#define CHECK(x) do { if(!(x)){std::fprintf(stderr,"failed line %d\n",__LINE__);std::abort();}}while(0)
int main(){
    CHECK(!cl_create(0));
    CHECK(!cl_turn_supported(1,0)&&!cl_turn_supported(0,1)&&cl_turn_supported(1,1));
    for(int i=0;i<3;i++){
        auto s=cl_create(1);
        CHECK(!cl_bind(s,1,i&1,i>>1));
        CHECK(!cl_bind(s,1,1,1));cl_destroy(s);
    }
    for(unsigned scope=0;scope<4;scope++)
    for(unsigned req=0;req<32;req++)
    for(unsigned local=0;local<32;local++)
    for(unsigned os=0;os<32;os++){
        auto s=cl_create(4);
        CHECK(!cl_consent(s,4,scope,req,local,os));
        CHECK(cl_bind(s,4,1,1));CHECK(!cl_dispatch(s,4,1,1));
        unsigned mask=req&local&os;
        if(scope==1)mask&=1;
        if((scope!=1&&scope!=2)||!(mask&1))mask=0;
        CHECK(unsigned(cl_consent(s,4,scope,req,local,os))==mask);
        CHECK(!cl_consent(s,4,2,31,31,31));
        CHECK(!cl_dispatch(s,3,1,1)&&!cl_dispatch(s,4,3,1));
        for(unsigned bit=1;bit<=32;bit*=2){
            CHECK(cl_dispatch(s,4,bit,bit)==bool(mask&bit));
            CHECK(!cl_dispatch(s,4,bit,bit));
        }
        cl_revoke(s);CHECK(!cl_dispatch(s,4,1,100));cl_destroy(s);
    }
    auto s=cl_create(7);CHECK(cl_bind(s,7,1,1));CHECK(cl_consent(s,7,2,31,31,31)==31);
    for(int i=0;i<9;i++) CHECK(cl_rate_kbps(s,1,0,0,0)==1000);
    CHECK(cl_rate_kbps(s,1,0,0,0)==1080);
    CHECK(cl_rate_kbps(s,0,0,0,0)==1000);
    CHECK(cl_rate_kbps(s,1,40,0,0)==1000);CHECK(cl_rate_kbps(s,1,40,0,0)==800);
    CHECK(cl_rate_kbps(s,1,0,0,81)==480);
    cl_revoke(s);CHECK(!cl_rate_kbps(s,1,0,0,0));cl_destroy(s);
    puts("PASS 131072 scope/request/local/platform cases + replay, revoke, TURN policy and rate traces");
}
