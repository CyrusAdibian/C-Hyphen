#ifndef CH_BINARY_CODEC_H
#define CH_BINARY_CODEC_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#if defined(_WIN32)
#define CH_API __declspec(dllexport)
#else
#define CH_API __attribute__((visibility("default")))
#endif

typedef struct ch_token {
    uint8_t type;
    int32_t line;
    int32_t column;
    int32_t end_line;
    int32_t end_column;
    const uint8_t* value;
    uint32_t value_len;
} ch_token;

CH_API int ch_write_tokens(const char* path, const ch_token* tokens, uint32_t count);
CH_API int ch_load_tokens(const char* path, ch_token** tokens_out, uint32_t* count_out);
CH_API int ch_load_ast_json(const char* path, uint8_t** data_out, uint32_t* len_out);
CH_API void ch_free_tokens(ch_token* tokens, uint32_t count);
CH_API void ch_free_buffer(void* data);

#ifdef __cplusplus
}
#endif

#endif /* CH_BINARY_CODEC_H */
