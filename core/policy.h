#pragma once
#include <stdint.h>
#ifdef __cplusplus
extern "C" {
#endif
typedef struct cl_session cl_session;
enum cl_cap { CL_VIEW=1, CL_TAP=2, CL_SCROLL=4, CL_TEXT=8, CL_SOUND=16 };
enum cl_scope { CL_WINDOW=1, CL_SCREEN=2 };
/* Local trusted adapter only. Caller supplies a unique nonzero session generation.
   One owner serializes all calls and drains queued work before destroying. */
cl_session* cl_create(uint64_t generation);
void cl_destroy(cl_session*);
int cl_bind(cl_session*, uint64_t generation, int mutual_identity_verified, int media_binding_verified);
int cl_consent(cl_session*, uint64_t generation, unsigned scope, unsigned requested, unsigned local, unsigned system);
int cl_dispatch(cl_session*,uint64_t generation,unsigned capability,uint64_t sequence);
void cl_revoke(cl_session*);
int cl_turn_supported(int relay_allowed,int udp_available);
unsigned cl_rate_kbps(cl_session*,int fresh,int loss_per_mille,int excess_ms,int queue_ms);
#ifdef __cplusplus
}
#endif
