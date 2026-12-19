#include "clearlink/session.h"
#include <new>

struct cl_owner {
    uint64_t id, epoch;
    cl_session* policy;
    unsigned denied = 0;
};

cl_owner* cl_open_local(uint64_t id, uint64_t epoch) {
    if (!id || !epoch) return nullptr;
    auto p = cl_create(epoch);
    if (!p) return nullptr;
    auto owner = new(std::nothrow) cl_owner{id, epoch, p};
    if (!owner) cl_destroy(p);
    return owner;
}
void cl_close_local(cl_owner* o) {
    if (!o) return;
    cl_revoke(o->policy);
    cl_destroy(o->policy);
    delete o;
}
int cl_verified_local(cl_owner* o, uint64_t id, uint64_t epoch) {
    return o && o->id == id && cl_bind(o->policy, epoch, 1, 1);
}
int cl_accept_local(cl_owner* o, uint64_t id, uint64_t epoch, unsigned scope,
                    unsigned requested, unsigned local, unsigned platform) {
    if (!o || o->id != id) return 0;
    return cl_consent(o->policy, epoch, scope, requested, local & ~o->denied, platform);
}
int cl_submit(cl_owner* o, const cl_operation* op) {
    return o && op && op->version == 1 && op->size == sizeof(*op) &&
           o->id == op->session_id && !(op->capability & o->denied) &&
           cl_dispatch(o->policy, op->epoch, op->capability, op->sequence);
}
void cl_stop_local(cl_owner* o, unsigned caps) {
    if (!o) return;
    o->denied |= caps;
    if (caps & CL_VIEW) cl_revoke(o->policy);
}
