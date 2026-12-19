#pragma once
#include "policy.h"
#ifdef __cplusplus
extern "C" {
#endif
typedef struct cl_feedback {
    uint32_t size, version;
    uint64_t epoch, sequence, received_bytes;
    uint32_t interval_ms, age_ms, packets, lost;
    int32_t jitter_us, excess_rtt_ms, send_ms, decode_ms, render_ms;
} cl_feedback;
/* Owner calls once per local 500 ms tick, null on timeout.
   age_ms is local elapsed time, never a subtraction of peer timestamps. */
unsigned cl_budget(cl_session*, const cl_feedback*, unsigned measured_ceiling_kbps);
int cl_bulk_ready(const cl_session*);
#ifdef __cplusplus
}
#endif
