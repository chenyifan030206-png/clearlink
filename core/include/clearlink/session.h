#pragma once
#include "policy.h"
#ifdef __cplusplus
extern "C" {
#endif
/* Single owner only. All operations synchronous. No borrowed buffers retained.
   Local adapter allocates a unique session per connection. Never deserialize handles. */
typedef struct cl_owner cl_owner;
typedef struct cl_operation {
    uint32_t version, size;
    uint64_t session_id, epoch, sequence;
    uint32_t capability;
} cl_operation;
cl_owner* cl_open_local(uint64_t session_id, uint64_t epoch);
void cl_close_local(cl_owner*);
/* Trusted transport callback, never a wire opcode. */
int cl_verified_local(cl_owner*, uint64_t id, uint64_t epoch);
int cl_accept_local(cl_owner*, uint64_t id, uint64_t epoch, unsigned scope,
                    unsigned requested, unsigned local, unsigned platform);
int cl_submit(cl_owner*, const cl_operation*);
void cl_stop_local(cl_owner*, unsigned capabilities);
#ifdef __cplusplus
}
#endif
