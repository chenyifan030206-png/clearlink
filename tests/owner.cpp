#include "clearlink/session.h"
#include <cstdlib>
#define REQUIRE(x) do { if (!(x)) std::abort(); } while(0)
int main() {
    for (unsigned i=1; i<=10000; ++i) {
        auto o = cl_open_local(9,i);
        cl_operation op{1,sizeof(cl_operation),9,i,1,CL_TAP};
        REQUIRE(!cl_submit(o,&op));
        REQUIRE(!cl_verified_local(o,8,i));
        REQUIRE(cl_verified_local(o,9,i));
        REQUIRE(!cl_submit(o,&op));
        REQUIRE(cl_accept_local(o,9,i,CL_SCREEN,31,31,31)==31);
        auto stale=op;
        stale.epoch--;
        REQUIRE(!cl_submit(o,&stale));
        stale=op;
        stale.session_id++;
        REQUIRE(!cl_submit(o,&stale));
        REQUIRE(cl_submit(o,&op) && !cl_submit(o,&op));
        ++op.sequence;
        cl_stop_local(o,CL_TAP|CL_SCROLL|CL_TEXT);
        REQUIRE(!cl_submit(o,&op));
        op.capability=CL_VIEW;
        REQUIRE(cl_submit(o,&op));
        cl_stop_local(o,CL_VIEW);
        cl_stop_local(o,CL_VIEW);
        ++op.sequence;
        REQUIRE(!cl_submit(o,&op));
        cl_close_local(o);
    }
}
