#include <stdlib.h>
#include "_interfaces.h"
#include "Program.h"

void Item_Ctor(Item* self, const char* n)
{
    CS2SX_TRACE("Item..ctor", "Program.cs");
    CS2SX_LINE(9);
    CS2SX_STR_STORE(self->f_Name, n);
}

Item* Item_New(const char* n)
{
    Item* self = (Item*)calloc(1, sizeof(Item));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Item__Destroy;
    self->_gc = Item_Gc;
    self->_class = &Item_ClassInfo;
    Item_Ctor(self, n);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Item_Free);
    return self;
}

const CS2SX_ClassInfo Item_ClassInfo = { "Item", NULL, NULL };

void Item_Gc(void* _self, CS2SX_GcVisit visit)
{
    Item* self = (Item*)_self; (void)self;
}

static void Item_GcDyn(void* self, CS2SX_GcVisit visit) { ((Item*)self)->_gc(self, visit); }
const CS2SX_GcKind Item_GcKind = { offsetof(Item, _rc), Item_GcDyn, (CS2SX_FreeFn)Item_Free };

void Item__Destroy(Item* self)
{
    CS2SX_StrDrop(self->f_Name); self->f_Name = NULL;
}

void Item_Free(Item* self)
{
    if (!self) return;
    Item* _o = (Item*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Item_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Item* Item_Retain(Item* self)
{
    if (self) ((Item*)self)->_rc++;
    return self;
}

int Rec_Equals(Rec* a, Rec* b)
{
    if (a == b) return 1;
    if (!a || !b) return 0;
    if (!(a->f_Data == b->f_Data)) return 0;
    if (!(a->f_Names == b->f_Names)) return 0;
    return 1;
}

const char* Rec_ToString(Rec* self)
{
    if (!self) return "";
    char* buf = _cs2sx_next_buf();
    return CS2SX_Format(buf, "Rec { Data = %s, Names = %s }", "int[]", "string[]");
}

Rec* Rec_New(int* Data, const char** Names)
{
    Rec* self = (Rec*)calloc(1, sizeof(Rec));
    if (!self) return NULL;
    self->_rc = 1;
    self->f_Data = CS2SX_Arr_Retain(Data);
    self->f_Names = CS2SX_Arr_Retain(Names);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Rec_Free);
    return self;
}

void Rec_Free(Rec* self)
{
    if (!self) return;
    if (--self->_rc > 0) return;
    free(self);
}

Rec* Rec_Retain(Rec* self)
{
    if (self) self->_rc++;
    return self;
}

const CS2SX_GcKind Rec_GcKind = { offsetof(Rec, _rc), CS2SX_GcLeaf, (CS2SX_FreeFn)Rec_Free };
const CS2SX_ClassInfo Rec_ClassInfo = { "Rec", NULL, (const char* (*)(void*))Rec_ToString };

// ── Struct: Bag ────────────────────────────────────────
int Bag_Equals(Bag a, Bag b)
{
    return memcmp(&a, &b, sizeof(Bag)) == 0;
}

void Bag_Keep(Bag* s)
{
    CS2SX_Arr_Retain(s->Vals);
    s->Tag = CS2SX_StrOwn(s->Tag);
}

void Bag_Drop(Bag* s)
{
    CS2SX_ReleaseLater((void*)s->Vals, (CS2SX_FreeFn)CS2SX_Arr_Free);
    CS2SX_StrDrop(s->Tag);
}

void Bag_Gc(Bag* s, CS2SX_GcVisit visit)
{
    (void)s; (void)visit;
}

void Has_Ctor(Has* self)
{
    CS2SX_TRACE("Has..ctor", "Program.cs");
    self->f_Data = CS2SX_Arr_Retain((int*)CS2SX_ArrNew(0, sizeof(int)));
}

Has* Has_New(void)
{
    Has* self = (Has*)calloc(1, sizeof(Has));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Has__Destroy;
    self->_gc = Has_Gc;
    self->_class = &Has_ClassInfo;
    Has_Ctor(self);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Has_Free);
    return self;
}

const CS2SX_ClassInfo Has_ClassInfo = { "Has", NULL, NULL };

void Has_Gc(void* _self, CS2SX_GcVisit visit)
{
    Has* self = (Has*)_self; (void)self;
}

static void Has_GcDyn(void* self, CS2SX_GcVisit visit) { ((Has*)self)->_gc(self, visit); }
const CS2SX_GcKind Has_GcKind = { offsetof(Has, _rc), Has_GcDyn, (CS2SX_FreeFn)Has_Free };

void Has__Destroy(Has* self)
{
    if (self->f_Data) { CS2SX_Arr_Free(self->f_Data); self->f_Data = NULL; }
}

void Has_Free(Has* self)
{
    if (!self) return;
    Has* _o = (Has*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Has_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Has* Has_Retain(Has* self)
{
    if (self) ((Has*)self)->_rc++;
    return self;
}

static int* _cs2sx_Has_IHas_get_Data(void* self) { return ((Has*)self)->f_Data; }
static void _cs2sx_Has_IHas_set_Data(void* self, int* value) { CS2SX_COLL_STORE(CS2SX_Arr, ((Has*)self)->f_Data, value); }

IHas_vtable Has_IHas_vtable_instance =
{
    .get_Data = (int* (*)(void*))_cs2sx_Has_IHas_get_Data,
    .set_Data = (void (*)(void*, int*))_cs2sx_Has_IHas_set_Data,
};


void Node_Ctor(Node* self)
{
    CS2SX_TRACE("Node..ctor", "Program.cs");
    self->f_Kids = CS2SX_Arr_Retain((Node**)CS2SX_ArrNewOwn(2, sizeof(Node*), (CS2SX_ArrKeepFn)Node_Retain, (void (*)(void*))Node_Free));
}

Node* Node_New(void)
{
    Node* self = (Node*)calloc(1, sizeof(Node));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Node__Destroy;
    self->_gc = Node_Gc;
    self->_class = &Node_ClassInfo;
    Node_Ctor(self);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Node_Free);
    return self;
}

const CS2SX_ClassInfo Node_ClassInfo = { "Node", NULL, NULL };

void Node_Gc(void* _self, CS2SX_GcVisit visit)
{
    Node* self = (Node*)_self; (void)self;
    if (visit) { for (int _ai = 0; self->f_Kids && _ai < CS2SX_ArrLen(self->f_Kids); _ai++) visit((void*)self->f_Kids[_ai], &Node_GcKind); }
    else if (self->f_Kids) { void* _o = (void*)self->f_Kids; self->f_Kids = NULL; CS2SX_ArrFree(_o); }
}

static void Node_GcDyn(void* self, CS2SX_GcVisit visit) { ((Node*)self)->_gc(self, visit); }
const CS2SX_GcKind Node_GcKind = { offsetof(Node, _rc), Node_GcDyn, (CS2SX_FreeFn)Node_Free };

void Node__Destroy(Node* self)
{
    CS2SX_ArrFree(self->f_Kids); self->f_Kids = NULL;
}

void Node_Free(Node* self)
{
    if (!self) return;
    Node* _o = (Node*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Node_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Node* Node_Retain(Node* self)
{
    if (self) ((Node*)self)->_rc++;
    return self;
}

CS2SX_ARR_STATIC(int, ArrayMemoryApp_s_arr, 4);
int ArrayMemoryApp_n = 3;
const char** ArrayMemoryApp_Keep = NULL;
int ArrayMemoryApp_sink;
void ArrayMemoryApp_Init(ArrayMemoryApp* self)
{
    if (!self) return;
    ((SwitchApp*)self)->OnInit = (void(*)(SwitchApp*))ArrayMemoryApp_OnInit;
    ((SwitchApp*)self)->OnFrame = (void(*)(SwitchApp*))ArrayMemoryApp_OnFrame;
    self->f_items = CS2SX_Arr_Retain((Item**)CS2SX_ArrFromInitOwn((Item*[]){ CS2SX_RETAIN(Item, Item_New("a")), CS2SX_RETAIN(Item, Item_New("b")) }, 2, sizeof(Item*), (CS2SX_ArrKeepFn)Item_Retain, (void (*)(void*))Item_Free));
    self->f_names = CS2SX_Arr_Retain((const char**)CS2SX_ArrNewOwn(3, sizeof(const char*), (CS2SX_ArrKeepFn)CS2SX_StrOwn, (void (*)(void*))CS2SX_StrDrop));
    self->f_jag = CS2SX_Arr_Retain((int**)CS2SX_ArrNewOwn(2, sizeof(int*), (CS2SX_ArrKeepFn)CS2SX_Arr_Retain, (void (*)(void*))CS2SX_Arr_Free));
    self->f_has = CS2SX_IFACE_KEEP(Has_as_IHas(Has_New()));
    self->f_copy = CS2SX_Arr_Retain((Item**)CS2SX_ArrNewOwn(2, sizeof(Item*), (CS2SX_ArrKeepFn)Item_Retain, (void (*)(void*))Item_Free));
    self->f_grow = CS2SX_Arr_Retain((int*)CS2SX_ArrNew(1, sizeof(int)));
}

int* ArrayMemoryApp_Make(int k)
{
    CS2SX_TRACE("ArrayMemoryApp.Make", "Program.cs");
    CS2SX_LINE(34);
    int* a = (int*)CS2SX_ArrNew(k, sizeof(int));
    CS2SX_LINE(34);
    CS2SX_AT(a, 0) = k;
    CS2SX_LINE(34);
    return a;
}

int ArrayMemoryApp_Sum(int* xs)
{
    CS2SX_TRACE("ArrayMemoryApp.Sum", "Program.cs");
    CS2SX_LINE(35);
    int s = 0;
    CS2SX_LINE(35);
    for (int _i_x = 0; _i_x < (int)(CS2SX_ArrLen(xs)); _i_x++)
    {
        int x = xs[_i_x];
        s += x;
    }
    CS2SX_LINE(35);
    return s;
}

void ArrayMemoryApp_Store(const char** xs)
{
    CS2SX_TRACE("ArrayMemoryApp.Store", "Program.cs");
    CS2SX_LINE(37);
    CS2SX_COLL_STORE(CS2SX_Arr, ArrayMemoryApp_Keep, xs);
}

struct _cap_0
{
    CS2SX_Env _hdr;
    int* loc;
};

static int _lambda_0(void* _env)
{
    CS2SX_TRACE("ArrayMemoryApp.<lambda>", "Program.cs");
    struct _cap_0* _c = (struct _cap_0*)_env;
    int* loc = _c->loc;
    return CS2SX_ArrLen(CS2SX_NN(loc));
}

static void _envdtor_0(void* _e)
{
    struct _cap_0* _c = (struct _cap_0*)_e;
    CS2SX_ReleaseLater((void*)_c->loc, (CS2SX_FreeFn)CS2SX_Arr_Free);
}

static void _envgc_0(void* _e, CS2SX_GcVisit visit)
{
    struct _cap_0* _c = (struct _cap_0*)_e;
    (void)_c; (void)visit;
}

void ArrayMemoryApp_OnInit(ArrayMemoryApp* self)
{
    CS2SX_TRACE("ArrayMemoryApp.OnInit", "Program.cs");
    CS2SX_LINE(41);
    Item* x = Item_New("x");
    CS2SX_LINE(42);
    CS2SX_COLL_STORE(CS2SX_Arr, self->f_items, (Item**)CS2SX_ArrFromInitOwn((Item*[]){ CS2SX_RETAIN(Item, x), CS2SX_RETAIN(Item, Item_New("y")) }, 2, sizeof(Item*), (CS2SX_ArrKeepFn)Item_Retain, (void (*)(void*))Item_Free));
    CS2SX_LINE(43);
    CS2SX_STR_STORE(CS2SX_AT(self->f_names, 0), "lit");
    CS2SX_LINE(43);
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "a%d", ArrayMemoryApp_n);
    CS2SX_STR_STORE(CS2SX_AT(self->f_names, 1), _sb0);
    CS2SX_LINE(43);
    char* _sb1 = _cs2sx_next_buf();
    snprintf(_sb1, CS2SX_STRBUF_SIZE, "%s%s", "b", Int_ToString((int)ArrayMemoryApp_n));
    CS2SX_STR_STORE(CS2SX_AT(self->f_names, 2), _sb1);
    CS2SX_LINE(44);
    CS2SX_COLL_STORE(CS2SX_Arr, CS2SX_AT(self->f_jag, 0), (int*)CS2SX_ArrNew(ArrayMemoryApp_n, sizeof(int)));
    CS2SX_LINE(45);
    CS2SX_COLL_STORE(CS2SX_Arr, CS2SX_AT(self->f_jag, 1), ArrayMemoryApp_Make(2));
    CS2SX_LINE(46);
    CS2SX_COLL_STORE(CS2SX_Arr, ArrayMemoryApp_s_arr, ArrayMemoryApp_Make(ArrayMemoryApp_n));
    CS2SX_LINE(48);
    int* loc = ArrayMemoryApp_Make(7);
    CS2SX_LINE(49);
    struct _cap_0* _env_0 = CS2SX_ENV_NEW(struct _cap_0);
    _env_0->loc = loc; ((void* (*)(void*))CS2SX_Arr_Retain)((void*)_env_0->loc);
    _env_0->_hdr._dtor = _envdtor_0;
    _env_0->_hdr._gc = _envgc_0;
    CS2SX_RC_STORE(CS2SX_Delegate_Retain, CS2SX_Delegate_Release, self->f_f, CS2SX_Delegate_New((void*)_lambda_0, _env_0, 1));
    CS2SX_LINE(50);
    char* _sb2 = _cs2sx_next_buf();
    _sb2 = CS2SX_Format(_sb2, "r%d", ArrayMemoryApp_n);
    CS2SX_ARC_STORE(Rec, self->f_rec, CS2SX_RETAIN(Rec, Rec_New(ArrayMemoryApp_Make(4), (const char**)CS2SX_ArrFromInitOwn((const char*[]){ CS2SX_StrOwn("q"), CS2SX_StrOwn(_sb2) }, 2, sizeof(const char*), (CS2SX_ArrKeepFn)CS2SX_StrOwn, (void (*)(void*))CS2SX_StrDrop))));
    CS2SX_LINE(51);
    CS2SX_COLL_STORE(CS2SX_Arr, self->f_bag.Vals, ArrayMemoryApp_Make(6));
    CS2SX_LINE(51);
    CS2SX_STR_STORE(self->f_bag.Tag, "t");
    CS2SX_LINE(52);
    IHas_set_Data(self->f_has, ArrayMemoryApp_Make(8));
    CS2SX_LINE(53);
    CS2SX_COLL_STORE(CS2SX_Arr, self->f_parts, CS2SX_StrArr_FromList(String_Split("a,b,c", ",")));
    CS2SX_LINE(54);
    CS2SX_ArrCopy(self->f_items, 0, self->f_copy, 0, 2, sizeof(*self->f_copy));
    CS2SX_LINE(55);
    CS2SX_COLL_STORE(CS2SX_Arr, self->f_grow, (int*)CS2SX_ArrResize(self->f_grow, 9, sizeof(int)));
    CS2SX_LINE(56);
    CS2SX_COLL_STORE(CS2SX_Arr, ArrayMemoryApp_s_arr, (int*)CS2SX_ArrResize(ArrayMemoryApp_s_arr, 10, sizeof(int)));
    CS2SX_LINE(57);
    char* _sb3 = _cs2sx_next_buf();
    _sb3 = CS2SX_Format(_sb3, "p%d", ArrayMemoryApp_n);
    const char** _pa_0 = (const char**)CS2SX_ArrNewOwn(2, sizeof(const char*), (CS2SX_ArrKeepFn)CS2SX_StrOwn, (void (*)(void*))CS2SX_StrDrop);
    _pa_0[0] = (const char*)CS2SX_ArrKeep(_pa_0, (void*)(_sb3));
    _pa_0[1] = (const char*)CS2SX_ArrKeep(_pa_0, (void*)("q"));
    ArrayMemoryApp_Store(_pa_0);
    CS2SX_LINE(58);
    Node* ring = Node_New();
    CS2SX_LINE(58);
    CS2SX_ARC_STORE(Node, CS2SX_AT(ring->f_Kids, 0), CS2SX_RETAIN(Node, Node_New()));
    CS2SX_LINE(58);
    CS2SX_ARC_STORE(Node, CS2SX_AT(CS2SX_NN(CS2SX_AT(ring->f_Kids, 0))->f_Kids, 0), CS2SX_RETAIN(Node, ring));
}

static int _lambda_1(int v)
{
    return v > 1;
}

void ArrayMemoryApp_Op(ArrayMemoryApp* self, int ph)
{
    CS2SX_TRACE("ArrayMemoryApp.Op", "Program.cs");
    CS2SX_LINE(63);
    switch (ph)
    {
        case 0:
            {
                CS2SX_LINE(65);
                int* a = (int*)CS2SX_ArrNew(ArrayMemoryApp_n, sizeof(int));
                CS2SX_LINE(65);
                ArrayMemoryApp_sink += CS2SX_ArrLen(a);
                CS2SX_LINE(65);
                break;
            }
        case 1:
            {
                CS2SX_LINE(66);
                int* a = ArrayMemoryApp_Make(ArrayMemoryApp_n);
                CS2SX_LINE(66);
                ArrayMemoryApp_sink += CS2SX_ArrLen(CS2SX_NN(a));
                CS2SX_LINE(66);
                break;
            }
        case 2:
            {
                CS2SX_LINE(67);
                CS2SX_COLL_STORE(CS2SX_Arr, CS2SX_AT(self->f_jag, 0), (int*)CS2SX_ArrNew(ArrayMemoryApp_n, sizeof(int)));
                CS2SX_LINE(67);
                ArrayMemoryApp_sink += CS2SX_ArrLen(CS2SX_NN(CS2SX_AT(self->f_jag, 0)));
                CS2SX_LINE(67);
                break;
            }
        case 3:
            {
                CS2SX_LINE(68);
                const char** s = (const char**)CS2SX_ArrNewOwn(ArrayMemoryApp_n, sizeof(const char*), (CS2SX_ArrKeepFn)CS2SX_StrOwn, (void (*)(void*))CS2SX_StrDrop);
                CS2SX_LINE(68);
                char* _sb4 = _cs2sx_next_buf();
                _sb4 = CS2SX_Format(_sb4, "x%d", ArrayMemoryApp_n);
                CS2SX_STR_STORE(CS2SX_AT(s, 0), _sb4);
                CS2SX_LINE(68);
                ArrayMemoryApp_sink += CS2SX_Str16Len(CS2SX_NN(CS2SX_AT(s, 0)));
                CS2SX_LINE(68);
                break;
            }
        case 4:
            {
                CS2SX_LINE(69);
                const char** parts = CS2SX_StrArr_FromList(String_Split("a,b,c", ","));
                CS2SX_LINE(69);
                ArrayMemoryApp_sink += CS2SX_ArrLen(CS2SX_NN(parts));
                CS2SX_LINE(69);
                break;
            }
        case 5:
            {
                CS2SX_LINE(70);
                u16* c = CS2SX_Str16ToArray("abc");
                CS2SX_LINE(70);
                ArrayMemoryApp_sink += CS2SX_ArrLen(CS2SX_NN(c));
                CS2SX_LINE(70);
                break;
            }
        case 6:
            {
                CS2SX_LINE(71);
                List_str* _list_1 = List_str_New();
                List_str_Add(_list_1, "a");
                List_str_Add(_list_1, "b");
                List_str* l = _list_1;
                CS2SX_LINE(71);
                const char** _toa_2 = (const char**)CS2SX_ArrNewOwn(l->count, sizeof(const char*), (CS2SX_ArrKeepFn)CS2SX_StrOwn, (void (*)(void*))CS2SX_StrDrop);
                for (int _i_3 = 0; _i_3 < l->count; _i_3++)
                  _toa_2[_i_3] = (const char*)CS2SX_ArrKeep(_toa_2, (void*)(List_str_Get(l, _i_3)));
                const char** a = _toa_2;
                CS2SX_LINE(71);
                ArrayMemoryApp_sink += CS2SX_ArrLen(CS2SX_NN(a));
                CS2SX_LINE(71);
                break;
            }
        case 7:
            {
                CS2SX_LINE(72);
                Item** a = (Item**)CS2SX_ArrFromInitOwn((Item*[]){ CS2SX_RETAIN(Item, Item_New("i")), CS2SX_RETAIN(Item, Item_New("j")) }, 2, sizeof(Item*), (CS2SX_ArrKeepFn)Item_Retain, (void (*)(void*))Item_Free);
                CS2SX_LINE(72);
                ArrayMemoryApp_sink += 2;
                CS2SX_LINE(72);
                break;
            }
        case 8:
            {
                CS2SX_LINE(73);
                CS2SX_COLL_STORE(CS2SX_Arr, self->f_items, (Item**)CS2SX_ArrFromInitOwn((Item*[]){ CS2SX_RETAIN(Item, Item_New("z")), CS2SX_RETAIN(Item, CS2SX_AT(self->f_items, 0)) }, 2, sizeof(Item*), (CS2SX_ArrKeepFn)Item_Retain, (void (*)(void*))Item_Free));
                CS2SX_LINE(73);
                ArrayMemoryApp_sink += CS2SX_ArrLen(CS2SX_NN(self->f_items));
                CS2SX_LINE(73);
                break;
            }
        case 9:
            {
                CS2SX_LINE(74);
                uint16_t* _chars_4 = CS2SX_Str16ToArray("abc");
                List_u16* _rev_5 = List_u16_New();
                for (int _i_6 = CS2SX_ArrLen(_chars_4) - 1; _i_6 >= 0; _i_6--)
                  List_u16_Add(_rev_5, _chars_4[_i_6]);
                ArrayMemoryApp_sink += _rev_5->count;
                CS2SX_LINE(74);
                break;
            }
        case 10:
            {
                CS2SX_LINE(75);
                __auto_type _src_7 = (int*)CS2SX_ArrFromInit((int[]){ 3, 1, 2 }, 3, sizeof(int));
                List_int* _where_8 = List_int_New();
                for (int _i_9 = 0; _i_9 < CS2SX_ArrLen(_src_7); _i_9++)
                {
                    int _e__where_8 = _src_7[_i_9];
                    if (_lambda_1(_e__where_8)) List_int_Add(_where_8, _e__where_8);
                }
                int* _toa_10 = (int*)CS2SX_ArrNew(_where_8->count, sizeof(int));
                for (int _i_11 = 0; _i_11 < _where_8->count; _i_11++)
                  _toa_10[_i_11] = List_int_Get(_where_8, _i_11);
                int* a = _toa_10;
                CS2SX_LINE(75);
                ArrayMemoryApp_sink += 2;
                CS2SX_LINE(75);
                break;
            }
        case 11:
            {
                CS2SX_LINE(76);
                int* _pa_12 = (int*)CS2SX_ArrFromInit((int[]){ 1, 2, 3 }, 3, sizeof(int));
                ArrayMemoryApp_sink += ArrayMemoryApp_Sum(_pa_12);
                CS2SX_LINE(76);
                break;
            }
        case 12:
            {
                CS2SX_LINE(77);
                Item** a = (Item**)CS2SX_ArrNewOwn(3, sizeof(Item*), (CS2SX_ArrKeepFn)Item_Retain, (void (*)(void*))Item_Free);
                CS2SX_LINE(77);
                CS2SX_ArrFillRef(a, (void*)(Item_New("f")), 0, 3);
                CS2SX_LINE(77);
                CS2SX_ArrFillRef(a, NULL, 0, 1);
                CS2SX_LINE(77);
                ArrayMemoryApp_sink += 3;
                CS2SX_LINE(77);
                break;
            }
        case 13:
            {
                CS2SX_LINE(78);
                CS2SX_COLL_STORE(CS2SX_Arr, self->f_parts, CS2SX_StrArr_FromList(String_Split("x,y", ",")));
                CS2SX_LINE(78);
                ArrayMemoryApp_sink += CS2SX_ArrLen(CS2SX_NN(self->f_parts));
                CS2SX_LINE(78);
                break;
            }
        case 14:
            {
                CS2SX_LINE(79);
                Node* r = Node_New();
                CS2SX_LINE(79);
                CS2SX_ARC_STORE(Node, CS2SX_AT(r->f_Kids, 0), CS2SX_RETAIN(Node, Node_New()));
                CS2SX_LINE(79);
                CS2SX_ARC_STORE(Node, CS2SX_AT(CS2SX_NN(CS2SX_AT(r->f_Kids, 0))->f_Kids, 1), CS2SX_RETAIN(Node, r));
                CS2SX_LINE(79);
                ArrayMemoryApp_sink += 1;
                CS2SX_LINE(79);
                break;
            }
    }
}

void ArrayMemoryApp_OnFrame(ArrayMemoryApp* self)
{
    CS2SX_TRACE("ArrayMemoryApp.OnFrame", "Program.cs");
    CS2SX_LINE(86);
    self->f_frame++;
    CS2SX_LINE(87);
    if (self->f_frame == 3)
    {
        CS2SX_LINE(89);
        char* _sb5 = _cs2sx_next_buf();
        _sb5 = CS2SX_Format(_sb5, "%d %s%s %s %d %d %d %d %d%s %d%s %d %s %s %d %s", CS2SX_ArrLen(CS2SX_NN(self->f_items)), CS2SX_NN(CS2SX_AT(self->f_items, 0))->f_Name, CS2SX_NN(CS2SX_AT(self->f_items, 1))->f_Name, String_JoinArr("|", self->f_names), CS2SX_AT(CS2SX_AT(self->f_jag, 1), 0), CS2SX_ArrLen(CS2SX_NN(ArrayMemoryApp_s_arr)), CS2SX_AT(ArrayMemoryApp_s_arr, 0), Func_int_Invoke(self->f_f), CS2SX_AT(CS2SX_NN(self->f_rec)->f_Data, 0), CS2SX_AT(CS2SX_NN(self->f_rec)->f_Names, 1), CS2SX_AT(self->f_bag.Vals, 0), self->f_bag.Tag, CS2SX_AT(IHas_get_Data(self->f_has), 0), String_JoinArr("", self->f_parts), CS2SX_NN(CS2SX_AT(self->f_copy, 1))->f_Name, CS2SX_ArrLen(CS2SX_NN(self->f_grow)), String_JoinArr("", ArrayMemoryApp_Keep));
        const char* _ps_13 = _sb5;
        printf("%s\n", _ps_13 ? _ps_13 : "");
    }
    CS2SX_LINE(94);
    int ph = (self->f_frame - 10) / 40;
    int off = (self->f_frame - 10) % 40;
    CS2SX_LINE(95);
    if (self->f_frame < 10)
    {
        CS2SX_LINE(95);
        return;
    }
    CS2SX_LINE(96);
    if (ph > 14)
    {
        CS2SX_LINE(96);
        if (self->f_frame == 10 + 15 * 40)
        {
            CS2SX_LINE(96);
            char* _sb6 = _cs2sx_next_buf();
            _sb6 = CS2SX_Format(_sb6, "done %s %s %s", CS2SX_BoolStr((ArrayMemoryApp_sink != 0)), CS2SX_NN(CS2SX_AT(self->f_items, 1))->f_Name, String_JoinArr("", self->f_parts));
            const char* _ps_14 = _sb6;
            printf("%s\n", _ps_14 ? _ps_14 : "");
        }
        CS2SX_LINE(96);
        return;
    }
    CS2SX_LINE(97);
    for (int j = 0; j < 20; j++)
    {
        CS2SX_LINE(97);
        ArrayMemoryApp_Op(self, ph);
    }
    CS2SX_LINE(98);
    if (off == 5)
    {
        CS2SX_LINE(98);
        self->f_a = CS2SX_HeapUsed();
    }
    CS2SX_LINE(99);
    if (off == 22)
    {
        CS2SX_LINE(99);
        self->f_b = CS2SX_HeapUsed();
    }
    CS2SX_LINE(100);
    if (off == 39)
    {
        CS2SX_LINE(103);
        long long x = (self->f_b - self->f_a) / 340;
        long long y = (CS2SX_HeapUsed() - self->f_b) / 340;
        CS2SX_LINE(104);
        char* _sb7 = _cs2sx_next_buf();
        _sb7 = CS2SX_Format(_sb7, "%s%d", ((x >= 4 && y >= 4 ? "leak " : "stable ")), ph);
        const char* _ps_15 = _sb7;
        printf("%s\n", _ps_15 ? _ps_15 : "");
    }
}

void ArrayMemoryApp_Free(ArrayMemoryApp* self)
{
    if (!self) return;
    CS2SX_ArrFree(self->f_items); self->f_items = NULL;
    CS2SX_ArrFree(self->f_names); self->f_names = NULL;
    CS2SX_ArrFree(self->f_jag); self->f_jag = NULL;
    if (self->f_f) { CS2SX_Delegate_Release(self->f_f); self->f_f = NULL; }
    if (self->f_rec) { Rec_Free(self->f_rec); self->f_rec = NULL; }
    Bag_Drop(&self->f_bag);
    if (self->f_has) { CS2SX_Iface_Free(self->f_has); self->f_has = NULL; }
    CS2SX_ArrFree(self->f_parts); self->f_parts = NULL;
    CS2SX_ArrFree(self->f_copy); self->f_copy = NULL;
    CS2SX_ArrFree(self->f_grow); self->f_grow = NULL;
    free(self);
}
