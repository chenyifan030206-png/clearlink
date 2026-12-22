#include <jni.h>
#include "clearlink/session.h"
extern "C" JNIEXPORT jboolean JNICALL
Java_org_clearlink_lab_MainActivity_policyTest(JNIEnv*, jobject) {
    auto o = cl_open_local(1,1);
    cl_operation op{1,sizeof(cl_operation),1,1,1,CL_VIEW};
    bool ok = o && !cl_submit(o,&op) && cl_verified_local(o,1,1)
        && cl_accept_local(o,1,1,CL_WINDOW,31,31,31)==CL_VIEW && cl_submit(o,&op);
    cl_stop_local(o, CL_VIEW);
    ++op.sequence;
    ok = ok && !cl_submit(o,&op);
    cl_close_local(o);
    return ok;
}
