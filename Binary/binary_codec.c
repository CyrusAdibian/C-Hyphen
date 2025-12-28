#include "binary_codec.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static const char MAGIC[4] = { 'C', 'H', 'B', 'C' };
static const uint8_t VERSION = 1;
static const uint8_t SECTION_TOKENS = 1;
static const uint8_t SECTION_AST_JSON = 2;

static void write_u8(FILE* f, uint8_t v) { fputc((int)v, f); }

static void write_u32(FILE* f, uint32_t v) {
    uint8_t b[4];
    b[0] = (uint8_t)(v & 0xFFu);
    b[1] = (uint8_t)((v >> 8) & 0xFFu);
    b[2] = (uint8_t)((v >> 16) & 0xFFu);
    b[3] = (uint8_t)((v >> 24) & 0xFFu);
    fwrite(b, 1, 4, f);
}

static void write_i32(FILE* f, int32_t v) { write_u32(f, (uint32_t)v); }

static int read_exact(FILE* f, void* dst, size_t len) {
    return fread(dst, 1, len, f) == len ? 0 : -1;
}

static int read_u8(FILE* f, uint8_t* v) {
    int c = fgetc(f);
    if (c == EOF) return -1;
    *v = (uint8_t)c;
    return 0;
}

static int read_u32(FILE* f, uint32_t* v) {
    uint8_t b[4];
    if (read_exact(f, b, 4) != 0) return -1;
    *v = (uint32_t)(b[0]) |
         ((uint32_t)(b[1]) << 8) |
         ((uint32_t)(b[2]) << 16) |
         ((uint32_t)(b[3]) << 24);
    return 0;
}

static int read_i32(FILE* f, int32_t* v) {
    uint32_t tmp = 0;
    if (read_u32(f, &tmp) != 0) return -1;
    *v = (int32_t)tmp;
    return 0;
}

static void free_tokens_internal(ch_token* tokens, uint32_t count) {
    if (!tokens) return;
    for (uint32_t i = 0; i < count; ++i) {
        if (tokens[i].value) free((void*)tokens[i].value);
    }
    free(tokens);
}

CH_API int ch_write_tokens(const char* path, const ch_token* tokens, uint32_t count) {
    if (!path || (!tokens && count > 0)) return -1;
    FILE* f = fopen(path, "wb");
    if (!f) return -2;

    if (fwrite(MAGIC, 1, sizeof(MAGIC), f) != sizeof(MAGIC)) { fclose(f); return -3; }
    write_u8(f, VERSION);
    write_u8(f, SECTION_TOKENS);
    write_u32(f, count);

    for (uint32_t i = 0; i < count; ++i) {
        const ch_token* t = &tokens[i];
        write_u8(f, t->type);
        write_i32(f, t->line);
        write_i32(f, t->column);
        write_i32(f, t->end_line);
        write_i32(f, t->end_column);
        write_u32(f, t->value_len);
        if (t->value_len > 0 && t->value) {
            fwrite(t->value, 1, t->value_len, f);
        }
    }

    fclose(f);
    return 0;
}

CH_API int ch_load_tokens(const char* path, ch_token** tokens_out, uint32_t* count_out) {
    if (!path || !tokens_out || !count_out) return -1;
    *tokens_out = NULL;
    *count_out = 0;

    FILE* f = fopen(path, "rb");
    if (!f) return -2;

    char magic[4];
    if (read_exact(f, magic, sizeof(magic)) != 0 || memcmp(magic, MAGIC, sizeof(MAGIC)) != 0) { fclose(f); return -3; }

    uint8_t version = 0;
    if (read_u8(f, &version) != 0 || version != VERSION) { fclose(f); return -4; }

    uint8_t section = 0;
    if (read_u8(f, &section) != 0 || section != SECTION_TOKENS) { fclose(f); return -5; }

    uint32_t count = 0;
    if (read_u32(f, &count) != 0) { fclose(f); return -6; }

    ch_token* toks = (ch_token*)calloc(count, sizeof(ch_token));
    if (!toks && count > 0) { fclose(f); return -7; }

    for (uint32_t i = 0; i < count; ++i) {
        uint8_t type = 0;
        if (read_u8(f, &type) != 0 ||
            read_i32(f, &toks[i].line) != 0 ||
            read_i32(f, &toks[i].column) != 0 ||
            read_i32(f, &toks[i].end_line) != 0 ||
            read_i32(f, &toks[i].end_column) != 0) {
            free_tokens_internal(toks, i);
            fclose(f);
            return -8;
        }
        toks[i].type = type;

        uint32_t len = 0;
        if (read_u32(f, &len) != 0) {
            free_tokens_internal(toks, i);
            fclose(f);
            return -9;
        }
        toks[i].value_len = len;

        if (len > 0) {
            uint8_t* buf = (uint8_t*)malloc(len + 1);
            if (!buf) {
                free_tokens_internal(toks, i);
                fclose(f);
                return -10;
            }
            if (read_exact(f, buf, len) != 0) {
                free(buf);
                free_tokens_internal(toks, i);
                fclose(f);
                return -11;
            }
            buf[len] = 0; /* null terminator for convenience */
            toks[i].value = buf;
        }
    }

    fclose(f);
    *tokens_out = toks;
    *count_out = count;
    return 0;
}

CH_API int ch_load_ast_json(const char* path, uint8_t** data_out, uint32_t* len_out) {
    if (!path || !data_out || !len_out) return -1;
    *data_out = NULL;
    *len_out = 0;

    FILE* f = fopen(path, "rb");
    if (!f) return -2;

    char magic[4];
    if (read_exact(f, magic, sizeof(magic)) != 0 || memcmp(magic, MAGIC, sizeof(MAGIC)) != 0) { fclose(f); return -3; }

    uint8_t version = 0;
    if (read_u8(f, &version) != 0 || version != VERSION) { fclose(f); return -4; }

    uint8_t section = 0;
    if (read_u8(f, &section) != 0 || section != SECTION_AST_JSON) { fclose(f); return -5; }

    uint32_t len = 0;
    if (read_u32(f, &len) != 0) { fclose(f); return -6; }

    uint8_t* buf = (uint8_t*)malloc(len + 1);
    if (!buf && len > 0) { fclose(f); return -7; }
    if (len > 0 && read_exact(f, buf, len) != 0) {
        free(buf);
        fclose(f);
        return -8;
    }
    buf[len] = 0;

    fclose(f);
    *data_out = buf;
    *len_out = len;
    return 0;
}

CH_API void ch_free_tokens(ch_token* tokens, uint32_t count) {
    free_tokens_internal(tokens, count);
}

CH_API void ch_free_buffer(void* data) {
    if (data) free(data);
}
