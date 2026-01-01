#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <stdbool.h>
#include <ctype.h>
#include <stdarg.h>
#include <strings.h>

#define ARRAY_INIT_CAP 8
#define DIAG_SOURCE "c-hyphen"

typedef enum {
    JSON_NULL,
    JSON_BOOL,
    JSON_NUMBER,
    JSON_STRING,
    JSON_ARRAY,
    JSON_OBJECT
} JsonType;

typedef struct JsonValue JsonValue;

typedef struct {
    JsonValue** items;
    size_t len;
    size_t cap;
} JsonArray;

typedef struct {
    char** keys;
    JsonValue** values;
    size_t len;
    size_t cap;
} JsonObject;

struct JsonValue {
    JsonType type;
    union {
        double number;
        int boolean;
        struct { char* s; size_t len; } str;
        JsonArray array;
        JsonObject obj;
    } u;
};

typedef struct {
    const char* data;
    size_t len;
    size_t pos;
} JsonParser;

static void* xmalloc(size_t sz) {
    void* p = malloc(sz);
    if (!p) {
        fprintf(stderr, "Out of memory\n");
        exit(1);
    }
    return p;
}

static char* xstrndup(const char* s, size_t len) {
    char* p = (char*)xmalloc(len + 1);
    memcpy(p, s, len);
    p[len] = '\0';
    return p;
}

static JsonValue* json_new(JsonType t) {
    JsonValue* v = (JsonValue*)xmalloc(sizeof(JsonValue));
    memset(v, 0, sizeof(JsonValue));
    v->type = t;
    if (t == JSON_ARRAY) {
        v->u.array.cap = ARRAY_INIT_CAP;
        v->u.array.items = (JsonValue**)xmalloc(sizeof(JsonValue*) * v->u.array.cap);
    } else if (t == JSON_OBJECT) {
        v->u.obj.cap = ARRAY_INIT_CAP;
        v->u.obj.keys = (char**)xmalloc(sizeof(char*) * v->u.obj.cap);
        v->u.obj.values = (JsonValue**)xmalloc(sizeof(JsonValue*) * v->u.obj.cap);
    }
    return v;
}

static void json_free(JsonValue* v) {
    if (!v) return;
    switch (v->type) {
        case JSON_STRING:
            free(v->u.str.s);
            break;
        case JSON_ARRAY:
            for (size_t i = 0; i < v->u.array.len; ++i) json_free(v->u.array.items[i]);
            free(v->u.array.items);
            break;
        case JSON_OBJECT:
            for (size_t i = 0; i < v->u.obj.len; ++i) {
                free(v->u.obj.keys[i]);
                json_free(v->u.obj.values[i]);
            }
            free(v->u.obj.keys);
            free(v->u.obj.values);
            break;
        default:
            break;
    }
    free(v);
}

static void json_array_push(JsonValue* arr, JsonValue* v) {
    if (!arr || arr->type != JSON_ARRAY) return;
    if (arr->u.array.len == arr->u.array.cap) {
        arr->u.array.cap *= 2;
        arr->u.array.items = (JsonValue**)realloc(arr->u.array.items, sizeof(JsonValue*) * arr->u.array.cap);
    }
    arr->u.array.items[arr->u.array.len++] = v;
}

static void json_object_put(JsonValue* obj, const char* key, JsonValue* val) {
    if (!obj || obj->type != JSON_OBJECT) return;
    if (obj->u.obj.len == obj->u.obj.cap) {
        obj->u.obj.cap *= 2;
        obj->u.obj.keys = (char**)realloc(obj->u.obj.keys, sizeof(char*) * obj->u.obj.cap);
        obj->u.obj.values = (JsonValue**)realloc(obj->u.obj.values, sizeof(JsonValue*) * obj->u.obj.cap);
    }
    obj->u.obj.keys[obj->u.obj.len] = xstrndup(key, strlen(key));
    obj->u.obj.values[obj->u.obj.len] = val;
    obj->u.obj.len++;
}

static void skip_ws(JsonParser* p) {
    while (p->pos < p->len) {
        char c = p->data[p->pos];
        if (c == ' ' || c == '\t' || c == '\r' || c == '\n') {
            p->pos++;
            continue;
        }
        break;
    }
}

static bool json_match(JsonParser* p, const char* lit) {
    size_t n = strlen(lit);
    if (p->pos + n > p->len) return false;
    if (strncmp(p->data + p->pos, lit, n) == 0) {
        p->pos += n;
        return true;
    }
    return false;
}

static JsonValue* parse_value(JsonParser* p);

static char decode_escape(char c) {
    switch (c) {
        case '"': return '"';
        case '\\': return '\\';
        case '/': return '/';
        case 'b': return '\b';
        case 'f': return '\f';
        case 'n': return '\n';
        case 'r': return '\r';
        case 't': return '\t';
        default: return c;
    }
}

static JsonValue* parse_string(JsonParser* p) {
    if (p->data[p->pos] != '"') return NULL;
    p->pos++;
    size_t cap = 64;
    size_t len = 0;
    char* buf = (char*)xmalloc(cap);
    while (p->pos < p->len) {
        char c = p->data[p->pos++];
        if (c == '"') break;
        if (c == '\\' && p->pos < p->len) {
            c = decode_escape(p->data[p->pos++]);
        }
        if (len + 1 >= cap) {
            cap *= 2;
            buf = (char*)realloc(buf, cap);
        }
        buf[len++] = c;
    }
    buf[len] = '\0';
    JsonValue* v = json_new(JSON_STRING);
    v->u.str.s = buf;
    v->u.str.len = len;
    return v;
}

static JsonValue* parse_number(JsonParser* p) {
    size_t start = p->pos;
    bool seen_dot = false;
    if (p->data[p->pos] == '-') p->pos++;
    while (p->pos < p->len) {
        char c = p->data[p->pos];
        if (c == '.') {
            if (seen_dot) break;
            seen_dot = true;
            p->pos++;
        } else if (isdigit((unsigned char)c)) {
            p->pos++;
        } else {
            break;
        }
    }
    size_t n = p->pos - start;
    char* tmp = xstrndup(p->data + start, n);
    double d = strtod(tmp, NULL);
    free(tmp);
    JsonValue* v = json_new(JSON_NUMBER);
    v->u.number = d;
    return v;
}

static JsonValue* parse_array(JsonParser* p) {
    if (p->data[p->pos] != '[') return NULL;
    p->pos++;
    JsonValue* arr = json_new(JSON_ARRAY);
    skip_ws(p);
    if (p->pos < p->len && p->data[p->pos] == ']') {
        p->pos++;
        return arr;
    }
    while (p->pos < p->len) {
        skip_ws(p);
        JsonValue* v = parse_value(p);
        if (!v) { json_free(arr); return NULL; }
        json_array_push(arr, v);
        skip_ws(p);
        if (p->pos < p->len && p->data[p->pos] == ',') {
            p->pos++;
            continue;
        }
        if (p->pos < p->len && p->data[p->pos] == ']') {
            p->pos++;
            break;
        }
    }
    return arr;
}

static JsonValue* parse_object(JsonParser* p) {
    if (p->data[p->pos] != '{') return NULL;
    p->pos++;
    JsonValue* obj = json_new(JSON_OBJECT);
    skip_ws(p);
    if (p->pos < p->len && p->data[p->pos] == '}') {
        p->pos++;
        return obj;
    }
    while (p->pos < p->len) {
        skip_ws(p);
        JsonValue* key = parse_string(p);
        if (!key) { json_free(obj); return NULL; }
        skip_ws(p);
        if (p->pos >= p->len || p->data[p->pos] != ':') { json_free(key); json_free(obj); return NULL; }
        p->pos++;
        skip_ws(p);
        JsonValue* val = parse_value(p);
        if (!val) { json_free(key); json_free(obj); return NULL; }
        json_object_put(obj, key->u.str.s, val);
        json_free(key);
        skip_ws(p);
        if (p->pos < p->len && p->data[p->pos] == ',') { p->pos++; continue; }
        if (p->pos < p->len && p->data[p->pos] == '}') { p->pos++; break; }
    }
    return obj;
}

static JsonValue* parse_value(JsonParser* p) {
    skip_ws(p);
    if (p->pos >= p->len) return NULL;
    char c = p->data[p->pos];
    if (c == '"') return parse_string(p);
    if (c == '{') return parse_object(p);
    if (c == '[') return parse_array(p);
    if (c == '-' || isdigit((unsigned char)c)) return parse_number(p);
    if (json_match(p, "true")) { JsonValue* v = json_new(JSON_BOOL); v->u.boolean = 1; return v; }
    if (json_match(p, "false")) { JsonValue* v = json_new(JSON_BOOL); v->u.boolean = 0; return v; }
    if (json_match(p, "null")) return json_new(JSON_NULL);
    return NULL;
}

static JsonValue* json_parse(const char* data, size_t len) {
    JsonParser p = { data, len, 0 };
    return parse_value(&p);
}

static JsonValue* json_obj_get(const JsonValue* obj, const char* key) {
    if (!obj || obj->type != JSON_OBJECT) return NULL;
    for (size_t i = 0; i < obj->u.obj.len; ++i) {
        if (strcmp(obj->u.obj.keys[i], key) == 0) return obj->u.obj.values[i];
    }
    return NULL;
}

static const char* json_string(const JsonValue* v) {
    if (!v || v->type != JSON_STRING) return NULL;
    return v->u.str.s;
}

typedef struct {
    char* data;
    size_t len;
    size_t cap;
} StrBuf;

static void sb_init(StrBuf* sb) {
    sb->cap = 256;
    sb->len = 0;
    sb->data = (char*)xmalloc(sb->cap);
    sb->data[0] = '\0';
}

static void sb_reserve(StrBuf* sb, size_t needed) {
    if (sb->len + needed + 1 <= sb->cap) return;
    while (sb->len + needed + 1 > sb->cap) sb->cap *= 2;
    sb->data = (char*)realloc(sb->data, sb->cap);
}

static void sb_append(StrBuf* sb, const char* s) {
    size_t n = strlen(s);
    sb_reserve(sb, n);
    memcpy(sb->data + sb->len, s, n);
    sb->len += n;
    sb->data[sb->len] = '\0';
}

static void sb_append_n(StrBuf* sb, const char* s, size_t n) {
    sb_reserve(sb, n);
    memcpy(sb->data + sb->len, s, n);
    sb->len += n;
    sb->data[sb->len] = '\0';
}

static void sb_append_ch(StrBuf* sb, char c) {
    sb_reserve(sb, 1);
    sb->data[sb->len++] = c;
    sb->data[sb->len] = '\0';
}

static void sb_append_fmt(StrBuf* sb, const char* fmt, ...) {
    va_list ap;
    va_start(ap, fmt);
    char tmp[1024];
    int written = vsnprintf(tmp, sizeof(tmp), fmt, ap);
    va_end(ap);
    if (written < 0) return;
    if ((size_t)written >= sizeof(tmp)) {
        size_t big = (size_t)written + 1;
        char* buf = (char*)xmalloc(big);
        va_start(ap, fmt);
        vsnprintf(buf, big, fmt, ap);
        va_end(ap);
        sb_append(sb, buf);
        free(buf);
    } else {
        sb_append_n(sb, tmp, (size_t)written);
    }
}

static char* json_escape(const char* s) {
    StrBuf sb;
    sb_init(&sb);
    sb_append_ch(&sb, '"');
    for (const char* p = s; p && *p; ++p) {
        char c = *p;
        switch (c) {
            case '\\': sb_append(&sb, "\\\\"); break;
            case '"': sb_append(&sb, "\\\""); break;
            case '\n': sb_append(&sb, "\\n"); break;
            case '\r': sb_append(&sb, "\\r"); break;
            case '\t': sb_append(&sb, "\\t"); break;
            default:
                if ((unsigned char)c < 0x20) {
                    sb_append_fmt(&sb, "\\u%04x", c);
                } else {
                    sb_append_ch(&sb, c);
                }
                break;
        }
    }
    sb_append_ch(&sb, '"');
    return sb.data;
}

static void sb_append_json_id(StrBuf* sb, const JsonValue* id) {
    if (!id) {
        sb_append(sb, "null");
        return;
    }
    switch (id->type) {
        case JSON_STRING: {
            char* esc = json_escape(id->u.str.s);
            sb_append(sb, esc);
            free(esc);
            break;
        }
        case JSON_NUMBER:
            sb_append_fmt(sb, "%.0f", id->u.number);
            break;
        case JSON_BOOL:
            sb_append(sb, id->u.boolean ? "true" : "false");
            break;
        default:
            sb_append(sb, "null");
            break;
    }
}

static void send_json(const char* json) {
    size_t len = strlen(json);
    printf("Content-Length: %zu\r\n\r\n", len);
    fwrite(json, 1, len, stdout);
    fflush(stdout);
}

static void send_response(const JsonValue* id, const char* result_json) {
    StrBuf sb;
    sb_init(&sb);
    sb_append(&sb, "{\"jsonrpc\":\"2.0\",\"id\":");
    sb_append_json_id(&sb, id);
    sb_append(&sb, ",\"result\":");
    sb_append(&sb, result_json);
    sb_append(&sb, "}");
    send_json(sb.data);
    free(sb.data);
}

static void send_error(const JsonValue* id, int code, const char* message) {
    char* msg = json_escape(message);
    StrBuf sb;
    sb_init(&sb);
    sb_append(&sb, "{\"jsonrpc\":\"2.0\",\"id\":");
    sb_append_json_id(&sb, id);
    sb_append_fmt(&sb, ",\"error\":{\"code\":%d,\"message\":%s}}", code, msg);
    free(msg);
    send_json(sb.data);
    free(sb.data);
}

static void send_notification(const char* method, const char* params_json) {
    StrBuf sb;
    sb_init(&sb);
    char* m = json_escape(method);
    sb_append(&sb, "{\"jsonrpc\":\"2.0\",\"method\":");
    sb_append(&sb, m);
    free(m);
    if (params_json) {
        sb_append(&sb, ",\"params\":");
        sb_append(&sb, params_json);
    }
    sb_append(&sb, "}");
    send_json(sb.data);
    free(sb.data);
}

typedef struct {
    char* uri;
    char* text;
    int version;
} Document;

static Document* g_docs = NULL;
static size_t g_doc_len = 0;
static size_t g_doc_cap = 0;

static Document* find_doc(const char* uri) {
    for (size_t i = 0; i < g_doc_len; ++i) {
        if (strcmp(g_docs[i].uri, uri) == 0) return &g_docs[i];
    }
    return NULL;
}

static Document* upsert_doc(const char* uri) {
    Document* d = find_doc(uri);
    if (d) return d;
    if (g_doc_len == g_doc_cap) {
        g_doc_cap = g_doc_cap == 0 ? ARRAY_INIT_CAP : g_doc_cap * 2;
        g_docs = (Document*)realloc(g_docs, g_doc_cap * sizeof(Document));
    }
    g_docs[g_doc_len].uri = xstrndup(uri, strlen(uri));
    g_docs[g_doc_len].text = xstrndup("", 0);
    g_docs[g_doc_len].version = 0;
    return &g_docs[g_doc_len++];
}

static void remove_doc(const char* uri) {
    for (size_t i = 0; i < g_doc_len; ++i) {
        if (strcmp(g_docs[i].uri, uri) == 0) {
            free(g_docs[i].uri);
            free(g_docs[i].text);
            if (i + 1 < g_doc_len) g_docs[i] = g_docs[g_doc_len - 1];
            g_doc_len--;
            return;
        }
    }
}

static void set_doc_text(Document* d, const char* text, int version) {
    if (!d) return;
    free(d->text);
    d->text = xstrndup(text, strlen(text));
    d->version = version;
}

static int hex_val(char c) {
    if (c >= '0' && c <= '9') return c - '0';
    if (c >= 'a' && c <= 'f') return 10 + (c - 'a');
    if (c >= 'A' && c <= 'F') return 10 + (c - 'A');
    return -1;
}

static char* uri_to_path(const char* uri) {
    const char* prefix = "file://";
    if (!uri || strncmp(uri, prefix, strlen(prefix)) != 0) return NULL;
    const char* p = uri + strlen(prefix);
    if (p[0] == '/' && p[1] == '/' && p[2] != '\0') p++;
    StrBuf path;
    sb_init(&path);
    while (*p) {
        if (*p == '%' && isxdigit((unsigned char)p[1]) && isxdigit((unsigned char)p[2])) {
            int hi = hex_val(p[1]);
            int lo = hex_val(p[2]);
            sb_append_ch(&path, (char)((hi << 4) | lo));
            p += 3;
            continue;
        }
        sb_append_ch(&path, *p);
        p++;
    }
    return path.data;
}

static char* read_file_text(const char* path) {
    if (!path) return NULL;
    FILE* f = fopen(path, "rb");
    if (!f) return NULL;
    if (fseek(f, 0, SEEK_END) != 0) { fclose(f); return NULL; }
    long sz = ftell(f);
    if (sz < 0) { fclose(f); return NULL; }
    rewind(f);
    char* buf = (char*)xmalloc((size_t)sz + 1);
    size_t n = fread(buf, 1, (size_t)sz, f);
    fclose(f);
    buf[n] = '\0';
    return buf;
}

static Document* ensure_doc_loaded(const char* uri) {
    Document* d = find_doc(uri);
    if (d) return d;
    char* path = uri_to_path(uri);
    if (!path) return NULL;
    char* text = read_file_text(path);
    free(path);
    if (!text) return NULL;
    d = upsert_doc(uri);
    set_doc_text(d, text, 0);
    free(text);
    return d;
}

static size_t position_to_offset(const char* text, int line, int character) {
    size_t idx = 0;
    int cur_line = 0;
    int cur_char = 0;
    while (text[idx] != '\0') {
        if (cur_line == line && cur_char == character) break;
        if (text[idx] == '\n') {
            cur_line++;
            cur_char = 0;
            idx++;
            if (cur_line > line) break;
            continue;
        }
        cur_char++;
        idx++;
    }
    return idx;
}

static char* apply_text_change(const char* orig, size_t start, size_t end, const char* insert) {
    size_t orig_len = strlen(orig);
    if (start > orig_len) start = orig_len;
    if (end > orig_len) end = orig_len;
    size_t insert_len = strlen(insert);
    size_t new_len = start + insert_len + (orig_len - end);
    char* out = (char*)xmalloc(new_len + 1);
    memcpy(out, orig, start);
    memcpy(out + start, insert, insert_len);
    memcpy(out + start + insert_len, orig + end, orig_len - end);
    out[new_len] = '\0';
    return out;
}

static char* substring(const char* s, size_t start, size_t end) {
    size_t len = strlen(s);
    if (start > len) start = len;
    if (end > len) end = len;
    if (end < start) end = start;
    return xstrndup(s + start, end - start);
}

static char* get_word_at(const char* text, size_t offset, size_t* start_out) {
    size_t len = strlen(text);
    if (len == 0) return xstrndup("", 0);
    if (offset > len) offset = len;
    size_t start = offset;
    while (start > 0) {
        char c = text[start - 1];
        if (isalnum((unsigned char)c) || c == '_' || c == '$') start--;
        else break;
    }
    size_t end = offset;
    while (end < len) {
        char c = text[end];
        if (isalnum((unsigned char)c) || c == '_' || c == '$') end++;
        else break;
    }
    if (start_out) *start_out = start;
    return substring(text, start, end);
}

static const char* keyword_list[] = {
    "if","else","for","while","return","class","public","private","protected","static",
    "void","int","float","double","bool","string","new","this","null","true","false",
    "import","package","try","catch","finally","throw","switch","case","default","break",
    "continue","Inject","enum","interface","abstract","final","const","var","let","cost",
    "function","async","await","yield","extends","implements","super","debugger","mut",
    "Insert","func","IsAsync","Using","using","Any","endl","Unique","Shared","System","out",
    "long","short","byte","uint","ulong","ushort","sbyte","decimal","char","character",
    "text","object","dynamic","unit","boolean"
};

static bool str_eq(const char* a, const char* b) {
    return a && b && strcmp(a, b) == 0;
}

static bool word_boundary(const char* text, size_t pos) {
    size_t len = strlen(text);
    if (pos == 0 || pos >= len) return true;
    char c = text[pos - 1];
    return !(isalnum((unsigned char)c) || c == '_' || c == '$');
}

static char* build_diagnostics_array(const Document* d) {
    if (!d) return xstrndup("[]", 2);
    StrBuf diags;
    sb_init(&diags);
    sb_append(&diags, "[");

    int stack[256];
    int stack_line[256];
    int top = 0;
    int line = 0, col = 0;
    const char* t = d->text;
    bool first = true;
    for (size_t i = 0; t[i]; ++i) {
        char c = t[i];
        if (c == '{') {
            if (top < 256) { stack[top] = (int)i; stack_line[top] = line; top++; }
        } else if (c == '}') {
            if (top > 0) {
                top--;
            } else {
                if (!first) sb_append(&diags, ",");
                first = false;
                sb_append_fmt(&diags, "{\"range\":{\"start\":{\"line\":%d,\"character\":%d},\"end\":{\"line\":%d,\"character\":%d}},\"severity\":1,\"source\":\"%s\",\"message\":\"Unmatched closing brace\"}",
                              line, col, line, col + 1, DIAG_SOURCE);
            }
        }
        if (c == '\n') { line++; col = 0; } else { col++; }
    }
    while (top > 0) {
        top--;
        if (!first) sb_append(&diags, ",");
        first = false;
        sb_append_fmt(&diags, "{\"range\":{\"start\":{\"line\":%d,\"character\":0},\"end\":{\"line\":%d,\"character\":0}},\"severity\":1,\"source\":\"%s\",\"message\":\"Unclosed brace\"}",
                      stack_line[top], stack_line[top], DIAG_SOURCE);
    }

    sb_append(&diags, "]");
    return diags.data;
}

static void send_diagnostics_for_doc(const Document* d) {
    if (!d) return;
    char* diags = build_diagnostics_array(d);
    StrBuf payload;
    sb_init(&payload);
    sb_append(&payload, "{\"uri\":");
    char* esc_uri = json_escape(d->uri);
    sb_append(&payload, esc_uri);
    free(esc_uri);
    sb_append(&payload, ",\"diagnostics\":");
    sb_append(&payload, diags);
    sb_append(&payload, "}");
    send_notification("textDocument/publishDiagnostics", payload.data);
    free(payload.data);
    free(diags);
}

static void handle_initialize(const JsonValue* id) {
    const char* caps =
        "{\"capabilities\":{"
        "\"textDocumentSync\":{\"openClose\":true,\"change\":2},"
        "\"completionProvider\":{\"resolveProvider\":true,\"triggerCharacters\":[\".\",\":\",\">\",\"_\",\"$\",\"a\",\"b\",\"c\",\"d\",\"e\",\"f\",\"g\",\"h\",\"i\",\"j\",\"k\",\"l\",\"m\",\"n\",\"o\",\"p\",\"q\",\"r\",\"s\",\"t\",\"u\",\"v\",\"w\",\"x\",\"y\",\"z\",\"A\",\"B\",\"C\",\"D\",\"E\",\"F\",\"G\",\"H\",\"I\",\"J\",\"K\",\"L\",\"M\",\"N\",\"O\",\"P\",\"Q\",\"R\",\"S\",\"T\",\"U\",\"V\",\"W\",\"X\",\"Y\",\"Z\"]},"
        "\"definitionProvider\":true,"
        "\"hoverProvider\":true,"
        "\"documentFormattingProvider\":true,"
        "\"diagnosticProvider\":{\"identifier\":\"c-hyphen\",\"interFileDependencies\":false,\"workspaceDiagnostics\":false}"
        "}}";
    send_response(id, caps);
}

static void handle_initialized() {
    send_notification("window/logMessage", "{\"type\":4,\"message\":\"c-hyphen LSP ready\"}");
}

static void handle_did_open(const JsonValue* params) {
    if (!params || params->type != JSON_OBJECT) return;
    const JsonValue* td = json_obj_get(params, "textDocument");
    if (!td || td->type != JSON_OBJECT) return;
    const char* uri = json_string(json_obj_get(td, "uri"));
    const char* text = json_string(json_obj_get(td, "text"));
    int version = 0;
    const JsonValue* v = json_obj_get(td, "version");
    if (v && v->type == JSON_NUMBER) version = (int)v->u.number;
    if (!uri || !text) return;
    Document* d = upsert_doc(uri);
    set_doc_text(d, text, version);
    send_diagnostics_for_doc(d);
}

static void handle_did_close(const JsonValue* params) {
    if (!params || params->type != JSON_OBJECT) return;
    const JsonValue* td = json_obj_get(params, "textDocument");
    if (!td || td->type != JSON_OBJECT) return;
    const char* uri = json_string(json_obj_get(td, "uri"));
    if (!uri) return;
    remove_doc(uri);
    StrBuf p;
    sb_init(&p);
    char* esc_uri = json_escape(uri);
    sb_append_fmt(&p, "{\"uri\":%s,\"diagnostics\":[]}", esc_uri);
    free(esc_uri);
    send_notification("textDocument/publishDiagnostics", p.data);
    free(p.data);
}

static void handle_did_change(const JsonValue* params) {
    if (!params || params->type != JSON_OBJECT) return;
    const JsonValue* td = json_obj_get(params, "textDocument");
    if (!td || td->type != JSON_OBJECT) return;
    const char* uri = json_string(json_obj_get(td, "uri"));
    if (!uri) return;
    int version = 0;
    const JsonValue* v = json_obj_get(td, "version");
    if (v && v->type == JSON_NUMBER) version = (int)v->u.number;
    Document* d = upsert_doc(uri);
    const JsonValue* changes = json_obj_get(params, "contentChanges");
    if (!changes || changes->type != JSON_ARRAY) return;
    for (size_t i = 0; i < changes->u.array.len; ++i) {
        const JsonValue* ch = changes->u.array.items[i];
        if (!ch || ch->type != JSON_OBJECT) continue;
        const char* new_text = json_string(json_obj_get(ch, "text"));
        if (!new_text) continue;
        const JsonValue* range = json_obj_get(ch, "range");
        if (!range || range->type != JSON_OBJECT) {
            set_doc_text(d, new_text, version);
            continue;
        }
        const JsonValue* start = json_obj_get(range, "start");
        const JsonValue* end = json_obj_get(range, "end");
        if (!start || !end || start->type != JSON_OBJECT || end->type != JSON_OBJECT) {
            set_doc_text(d, new_text, version);
            continue;
        }
        int sl = 0, sc = 0, el = 0, ec = 0;
        const JsonValue* slv = json_obj_get(start, "line"); if (slv && slv->type == JSON_NUMBER) sl = (int)slv->u.number;
        const JsonValue* scv = json_obj_get(start, "character"); if (scv && scv->type == JSON_NUMBER) sc = (int)scv->u.number;
        const JsonValue* elv = json_obj_get(end, "line"); if (elv && elv->type == JSON_NUMBER) el = (int)elv->u.number;
        const JsonValue* ecv = json_obj_get(end, "character"); if (ecv && ecv->type == JSON_NUMBER) ec = (int)ecv->u.number;
        size_t start_off = position_to_offset(d->text, sl, sc);
        size_t end_off = position_to_offset(d->text, el, ec);
        char* updated = apply_text_change(d->text, start_off, end_off, new_text);
        set_doc_text(d, updated, version);
        free(updated);
    }
    send_diagnostics_for_doc(d);
}

static void append_completion_items(StrBuf* sb, const char* prefix) {
    bool first = true;
    for (size_t i = 0; i < sizeof(keyword_list)/sizeof(keyword_list[0]); ++i) {
        const char* kw = keyword_list[i];
        if (prefix && *prefix && strncasecmp(kw, prefix, strlen(prefix)) != 0) continue;
        if (!first) sb_append(sb, ",");
        first = false;
        char* label = json_escape(kw);
        sb_append_fmt(sb, "{\"label\":%s,\"kind\":14,\"detail\":\"keyword\"}", label);
        free(label);
    }
}

static void handle_completion(const JsonValue* id, const JsonValue* params) {
    if (!params || params->type != JSON_OBJECT) return;
    const JsonValue* td = json_obj_get(params, "textDocument");
    const JsonValue* pos = json_obj_get(params, "position");
    if (!td || !pos || td->type != JSON_OBJECT || pos->type != JSON_OBJECT) return;
    const char* uri = json_string(json_obj_get(td, "uri"));
    if (!uri) return;
    Document* d = ensure_doc_loaded(uri);
    int line = 0, character = 0;
    const JsonValue* lv = json_obj_get(pos, "line"); if (lv && lv->type == JSON_NUMBER) line = (int)lv->u.number;
    const JsonValue* cv = json_obj_get(pos, "character"); if (cv && cv->type == JSON_NUMBER) character = (int)cv->u.number;
    size_t start = 0;
    char* word = NULL;
    if (d && d->text) {
        size_t offset = position_to_offset(d->text, line, character);
        word = get_word_at(d->text, offset, &start);
    } else {
        word = xstrndup("", 0);
    }
    StrBuf items;
    sb_init(&items);
    sb_append(&items, "{\"isIncomplete\":false,\"items\":[");
    append_completion_items(&items, word);
    sb_append(&items, "]}");
    send_response(id, items.data);
    free(items.data);
    free(word);
}

static bool find_word_location(const char* text, const char* word, int* out_line, int* out_char) {
    if (!text || !word || !*word) return false;
    size_t word_len = strlen(word);
    int line = 0;
    int col = 0;
    for (size_t i = 0; text[i]; ++i) {
        if (text[i] == '\n') { line++; col = 0; continue; }
        if (text[i] == word[0]) {
            if (strncmp(text + i, word, word_len) == 0) {
                if (word_boundary(text, i) && word_boundary(text, i + word_len)) {
                    *out_line = line;
                    *out_char = col;
                    return true;
                }
            }
        }
        col++;
    }
    return false;
}

static void handle_definition(const JsonValue* id, const JsonValue* params) {
    if (!params || params->type != JSON_OBJECT) return;
    const JsonValue* td = json_obj_get(params, "textDocument");
    const JsonValue* pos = json_obj_get(params, "position");
    if (!td || !pos || td->type != JSON_OBJECT || pos->type != JSON_OBJECT) return;
    const char* uri = json_string(json_obj_get(td, "uri"));
    if (!uri) return;
    Document* d = find_doc(uri);
    if (!d) { send_error(id, -32602, "Unknown document"); return; }
    int line = 0, character = 0;
    const JsonValue* lv = json_obj_get(pos, "line"); if (lv && lv->type == JSON_NUMBER) line = (int)lv->u.number;
    const JsonValue* cv = json_obj_get(pos, "character"); if (cv && cv->type == JSON_NUMBER) character = (int)cv->u.number;
    size_t offset = position_to_offset(d->text, line, character);
    size_t start = 0;
    char* word = get_word_at(d->text, offset, &start);
    int def_line = 0, def_char = 0;
    bool found = find_word_location(d->text, word, &def_line, &def_char);
    StrBuf res;
    sb_init(&res);
    sb_append(&res, "[");
    if (found) {
        char* esc_uri = json_escape(uri);
        sb_append_fmt(&res,
                      "{\"uri\":%s,\"range\":{\"start\":{\"line\":%d,\"character\":%d},\"end\":{\"line\":%d,\"character\":%d}}}",
                      esc_uri, def_line, def_char, def_line, def_char + (int)strlen(word));
        free(esc_uri);
    }
    sb_append(&res, "]");
    send_response(id, res.data);
    free(res.data);
    free(word);
}

static void handle_hover(const JsonValue* id, const JsonValue* params) {
    if (!params || params->type != JSON_OBJECT) return;
    const JsonValue* td = json_obj_get(params, "textDocument");
    const JsonValue* pos = json_obj_get(params, "position");
    if (!td || !pos || td->type != JSON_OBJECT || pos->type != JSON_OBJECT) return;
    const char* uri = json_string(json_obj_get(td, "uri"));
    if (!uri) return;
    Document* d = find_doc(uri);
    if (!d) { send_error(id, -32602, "Unknown document"); return; }
    int line = 0, character = 0;
    const JsonValue* lv = json_obj_get(pos, "line"); if (lv && lv->type == JSON_NUMBER) line = (int)lv->u.number;
    const JsonValue* cv = json_obj_get(pos, "character"); if (cv && cv->type == JSON_NUMBER) character = (int)cv->u.number;
    size_t offset = position_to_offset(d->text, line, character);
    size_t start = 0;
    char* word = get_word_at(d->text, offset, &start);
    StrBuf contents;
    sb_init(&contents);
    sb_append(&contents, "{\"contents\":{\"kind\":\"markdown\",\"value\":");
    StrBuf body;
    sb_init(&body);
    sb_append(&body, "```c-hyphen\n");
    sb_append(&body, word[0] ? word : "(unknown)");
    sb_append(&body, "\n```\nSymbol info.");
    char* esc = json_escape(body.data);
    sb_append(&contents, esc);
    free(esc);
    sb_append(&contents, "},\"range\":{");
    sb_append_fmt(&contents,
                  "\"start\":{\"line\":%d,\"character\":%zu},\"end\":{\"line\":%d,\"character\":%zu}",
                  line, start, line, start + strlen(word));
    sb_append(&contents, "}}");
    send_response(id, contents.data);
    free(contents.data);
    free(body.data);
    free(word);
}

static void handle_text_document_diagnostic(const JsonValue* id, const JsonValue* params) {
    if (!params || params->type != JSON_OBJECT) return;
    const JsonValue* td = json_obj_get(params, "textDocument");
    if (!td || td->type != JSON_OBJECT) { send_error(id, -32602, "Invalid params"); return; }
    const char* uri = json_string(json_obj_get(td, "uri"));
    if (!uri) { send_error(id, -32602, "Missing uri"); return; }
    Document* d = find_doc(uri);
    if (!d) { send_error(id, -32602, "Unknown document"); return; }
    char* diags = build_diagnostics_array(d);
    StrBuf res;
    sb_init(&res);
    sb_append(&res, "{\"kind\":\"full\",\"items\":");
    sb_append(&res, diags);
    sb_append(&res, "}");
    send_response(id, res.data);
    free(diags);
    free(res.data);
}

static void format_document(const Document* d, StrBuf* out) {
    const char* text = d->text;
    int indent = 0;
    const int indent_size = 4;
    size_t i = 0;
    while (text[i]) {
        StrBuf linebuf;
        sb_init(&linebuf);
        while (text[i] == '\r') i++;
        bool reduce = false;
        if (text[i] == '}') reduce = true;
        if (reduce && indent > 0) indent--;
        for (int k = 0; k < indent * indent_size; ++k) sb_append_ch(&linebuf, ' ');
        while (text[i] && text[i] != '\n') {
            sb_append_ch(&linebuf, text[i]);
            i++;
        }
        while (linebuf.len > 0 && (linebuf.data[linebuf.len - 1] == ' ' || linebuf.data[linebuf.len - 1] == '\t')) {
            linebuf.data[--linebuf.len] = '\0';
        }
        sb_append(&linebuf, "\n");
        sb_append(out, linebuf.data);
        for (size_t j = 0; j < linebuf.len; ++j) {
            if (linebuf.data[j] == '{') indent++;
            else if (linebuf.data[j] == '}' && indent > 0) indent--;
        }
        free(linebuf.data);
        if (text[i] == '\n') i++;
    }
    if (out->len > 0 && out->data[out->len - 1] != '\n') sb_append(out, "\n");
}

static int count_lines(const char* text) {
    int lines = 0;
    for (size_t i = 0; text[i]; ++i) if (text[i] == '\n') lines++;
    return lines;
}

static void handle_formatting(const JsonValue* id, const JsonValue* params) {
    if (!params || params->type != JSON_OBJECT) return;
    const JsonValue* td = json_obj_get(params, "textDocument");
    if (!td || td->type != JSON_OBJECT) return;
    const char* uri = json_string(json_obj_get(td, "uri"));
    if (!uri) return;
    Document* d = find_doc(uri);
    if (!d) { send_error(id, -32602, "Unknown document"); return; }
    StrBuf formatted;
    sb_init(&formatted);
    format_document(d, &formatted);
    int total_lines = count_lines(d->text) + 1;
    char* esc_text = json_escape(formatted.data);
    StrBuf res;
    sb_init(&res);
    sb_append(&res, "[");
    sb_append_fmt(&res,
                  "{\"range\":{\"start\":{\"line\":0,\"character\":0},\"end\":{\"line\":%d,\"character\":0}},\"newText\":%s}",
                  total_lines, esc_text);
    sb_append(&res, "]");
    send_response(id, res.data);
    free(esc_text);
    free(res.data);
    free(formatted.data);
}

static void handle_completion_resolve(const JsonValue* id, const JsonValue* params) {
    if (!params) return;
    StrBuf sb;
    sb_init(&sb);
    sb_append(&sb, "{\"detail\":\"c-hyphen keyword\",\"documentation\":\"Completion from c-hyphen LSP\"}");
    send_response(id, sb.data);
    free(sb.data);
}

static int read_message(char** out_body, size_t* out_len) {
    char header[512];
    size_t content_length = 0;
    while (fgets(header, sizeof(header), stdin)) {
        if (strcmp(header, "\r\n") == 0 || strcmp(header, "\n") == 0) break;
        if (strncasecmp(header, "Content-Length:", 15) == 0) {
            content_length = (size_t)strtoul(header + 15, NULL, 10);
        }
    }
    if (content_length == 0) return 0;
    char* buf = (char*)xmalloc(content_length + 1);
    size_t read = fread(buf, 1, content_length, stdin);
    if (read != content_length) { free(buf); return -1; }
    buf[content_length] = '\0';
    *out_body = buf;
    *out_len = content_length;
    return 1;
}

int main(void) {
    while (1) {
        char* body = NULL;
        size_t len = 0;
        int r = read_message(&body, &len);
        if (r <= 0) break;
        JsonValue* root = json_parse(body, len);
        free(body);
        if (!root || root->type != JSON_OBJECT) { json_free(root); continue; }
        const JsonValue* id = json_obj_get(root, "id");
        const JsonValue* method = json_obj_get(root, "method");
        const JsonValue* params = json_obj_get(root, "params");
        if (!method || method->type != JSON_STRING) { json_free(root); continue; }
        const char* m = method->u.str.s;
        if (str_eq(m, "initialize")) handle_initialize(id);
        else if (str_eq(m, "initialized")) handle_initialized();
        else if (str_eq(m, "textDocument/didOpen")) handle_did_open(params);
        else if (str_eq(m, "textDocument/didClose")) handle_did_close(params);
        else if (str_eq(m, "textDocument/didChange")) handle_did_change(params);
        else if (str_eq(m, "textDocument/completion")) handle_completion(id, params);
        else if (str_eq(m, "completionItem/resolve")) handle_completion_resolve(id, params);
        else if (str_eq(m, "textDocument/definition")) handle_definition(id, params);
        else if (str_eq(m, "textDocument/hover")) handle_hover(id, params);
        else if (str_eq(m, "textDocument/formatting")) handle_formatting(id, params);
        else if (str_eq(m, "textDocument/diagnostic")) handle_text_document_diagnostic(id, params);
        else send_error(id, -32601, "Method not found");
        json_free(root);
    }
    return 0;
}
