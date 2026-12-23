#include <stdlib.h>
#include "_generics.h"
#include "Program.h"
#include "CS2SX_Collections.h"

void Player_Ctor(Player* self, const char* n, int s)
{
    CS2SX_TRACE("Player..ctor", "Program.cs");
    self->f_Name = CS2SX_StrOwn("");
    CS2SX_LINE(7);
    CS2SX_STR_STORE(self->f_Name, n);
    CS2SX_LINE(7);
    self->f_Score = s;
}

Player* Player_New(const char* n, int s)
{
    Player* self = (Player*)calloc(1, sizeof(Player));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Player__Destroy;
    self->_gc = Player_Gc;
    self->_class = &Player_ClassInfo;
    Player_Ctor(self, n, s);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Player_Free);
    return self;
}

const CS2SX_ClassInfo Player_ClassInfo = { "Player", NULL, NULL };

void Player_Gc(void* _self, CS2SX_GcVisit visit)
{
    Player* self = (Player*)_self; (void)self;
}

static void Player_GcDyn(void* self, CS2SX_GcVisit visit) { ((Player*)self)->_gc(self, visit); }
const CS2SX_GcKind Player_GcKind = { offsetof(Player, _rc), Player_GcDyn, (CS2SX_FreeFn)Player_Free };

void Player__Destroy(Player* self)
{
    CS2SX_StrDrop(self->f_Name); self->f_Name = NULL;
}

void Player_Free(Player* self)
{
    if (!self) return;
    Player* _o = (Player*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Player_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Player* Player_Retain(Player* self)
{
    if (self) ((Player*)self)->_rc++;
    return self;
}

void ProbeApp_Init(ProbeApp* self)
{
    if (!self) return;
    ((SwitchApp*)self)->OnInit = (void(*)(SwitchApp*))ProbeApp_OnInit;
}

static int _lambda_0(Player* x)
{
    return CS2SX_NN(x)->f_Score;
}

static const char* _lambda_1(Player* x)
{
    return CS2SX_NN(x)->f_Name;
}

static const char* _lambda_2(Player* x)
{
    return CS2SX_NN(x)->f_Name;
}

static double _lambda_3(Player* x)
{
    return CS2SX_NN(x)->f_Score;
}

static int _lambda_4(Player* x)
{
    return CS2SX_NN(x)->f_Score == 10;
}

static int _lambda_5(Player* x)
{
    return CS2SX_NN(x)->f_Score > 99;
}

static int _lambda_6(Player* x)
{
    return CS2SX_NN(x)->f_Score == 10;
}

static int _lambda_7(Player* x)
{
    return String_StartsWith(CS2SX_NN(CS2SX_NN(x)->f_Name), "C");
}

static int _lambda_8(Player* x)
{
    return CS2SX_NN(x)->f_Score > 0;
}

static double _lambda_9(Player* x)
{
    return CS2SX_NN(x)->f_Score;
}

static int _lambda_10(Player* x)
{
    return CS2SX_NN(x)->f_Score;
}

static int _lambda_11(int x)
{
    return x;
}

static int _lambda_12(Player* x)
{
    return CS2SX_Str16Len(CS2SX_NN(CS2SX_NN(x)->f_Name));
}

static const char* _lambda_13(Player* x)
{
    return CS2SX_NN(x)->f_Name;
}

static int _lambda_14(Player* x)
{
    return CS2SX_NN(x)->f_Score;
}

static int _lambda_15(Player* x, int i)
{
    return i % 2 == 0;
}

static const char* _lambda_16(Player* x)
{
    return CS2SX_NN(x)->f_Name;
}

static const char* _lambda_17(Player* x, int i)
{
    char* _sb2 = _cs2sx_next_buf();
    _sb2 = CS2SX_Format(_sb2, "%d%s", i, CS2SX_NN(x)->f_Name);
    return _sb2;
}

static int _lambda_18(Player* x)
{
    return CS2SX_NN(x)->f_Score;
}

static double _lambda_19(List_int* l)
{
    return CS2SX_NN(l)->count;
}

static List_int* _lambda_20(List_int* l)
{
    return l;
}

static int _lambda_21(_Tuple2_str_int x, _Tuple2_str_int y)
{
    return ({ __auto_type _cmp_a = (x.item2); __auto_type _cmp_b = (y.item2); (_cmp_a > _cmp_b) - (_cmp_a < _cmp_b); });
}

void ProbeApp_OnInit(ProbeApp* self)
{
    CS2SX_TRACE("ProbeApp.OnInit", "Program.cs");
    CS2SX_LINE(13);
    List_Player* _list_0 = List_Player_New();
    List_Player_Add(_list_0, Player_New("Ann", 30));
    List_Player_Add(_list_0, Player_New("Bob", 10));
    List_Player_Add(_list_0, Player_New("Cid", 20));
    List_Player_Add(_list_0, Player_New("Dan", 10));
    List_Player* p = _list_0;
    CS2SX_LINE(14);
    List_Player* _ord_1 = List_Player_New();
    for (int _i_2 = 0; _i_2 < p->count; _i_2++)
      List_Player_Add(_ord_1, List_Player_Get(p, _i_2));
    for (int _i_2 = 1; _i_2 < _ord_1->count; _i_2++)
    {
        Player* _otmp_4 = _ord_1->data[_i_2];
        int _j_3 = _i_2 - 1;
        while (_j_3 >= 0 && (_lambda_0(_ord_1->data[_j_3]) != _lambda_0(_otmp_4) ? (_lambda_0(_ord_1->data[_j_3]) < _lambda_0(_otmp_4)) : 0))
          { _ord_1->data[_j_3+1] = _ord_1->data[_j_3]; _j_3--; }
        _ord_1->data[_j_3+1] = _otmp_4;
    }
    List_Player* _tak_5 = List_Player_New();
    for (int _i_6 = 0; _i_6 < 2 && _i_6 < _ord_1->count; _i_6++)
      List_Player_Add(_tak_5, List_Player_Get(_ord_1, _i_6));
    List_str* _sel_7 = List_str_New();
    for (int _i_8 = 0; _i_8 < _tak_5->count; _i_8++)
    {
        Player* _e__sel_7 = List_Player_Get(_tak_5, _i_8);
        List_str_Add(_sel_7, (const char*)_lambda_1(_e__sel_7));
    }
    List_Player* _skp_9 = List_Player_New();
    for (int _i_10 = 1; _i_10 < p->count; _i_10++)
      List_Player_Add(_skp_9, List_Player_Get(p, _i_10));
    List_str* _sel_11 = List_str_New();
    for (int _i_12 = 0; _i_12 < _skp_9->count; _i_12++)
    {
        Player* _e__sel_11 = List_Player_Get(_skp_9, _i_12);
        List_str_Add(_sel_11, (const char*)_lambda_2(_e__sel_11));
    }
    double _avgs_14 = 0.0;
    for (int _i_13 = 0; _i_13 < p->count; _i_13++)
      _avgs_14 += (double)_lambda_3(List_Player_Get(p, _i_13));
    Player* _first_16 = NULL;
    int _found_17 = 0;
    for (int _i_15 = 0; _i_15 < p->count; _i_15++)
    {
        if (_lambda_4(List_Player_Get(p, _i_15))) { _first_16 = List_Player_Get(p, _i_15); _found_17++; break; }
    }
    Player* _fod_19 = NULL;
    for (int _i_18 = 0; _i_18 < p->count; _i_18++)
    {
        if (_lambda_5(List_Player_Get(p, _i_18))) { _fod_19 = List_Player_Get(p, _i_18); break; }
    }
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "1 %s %s %s %s %s", String_Join(",", _sel_7), String_Join(",", _sel_11), Double_ToString((p->count > 0 ? _avgs_14 / p->count : (CS2SX_ThrowNoElements(), 0.0))), CS2SX_NN((_found_17 ? _first_16 : (CS2SX_ThrowInvalidOp("Sequence contains no matching element"), _first_16)))->f_Name, (((_fod_19 != NULL ? _fod_19->f_Name : NULL) ?: "none")));
    const char* _ps_20 = _sb0;
    printf("%s\n", _ps_20 ? _ps_20 : "");
    CS2SX_LINE(16);
    int _cnt_22 = 0;
    for (int _i_21 = 0; _i_21 < p->count; _i_21++)
      if (_lambda_6(List_Player_Get(p, _i_21))) _cnt_22++;
    int _any_24 = 0;
    for (int _i_23 = 0; _i_23 < p->count; _i_23++)
      if (_lambda_7(List_Player_Get(p, _i_23))) { _any_24 = 1; break; }
    int _all_26 = 1;
    for (int _i_25 = 0; _i_25 < p->count; _i_25++)
      if (!_lambda_8(List_Player_Get(p, _i_25))) { _all_26 = 0; break; }
    int _sum_28 = 0;
    for (int _i_27 = 0; _i_27 < p->count; _i_27++)
      _sum_28 += (int)_lambda_9(List_Player_Get(p, _i_27));
    List_int* _sel_29 = List_int_New();
    for (int _i_30 = 0; _i_30 < p->count; _i_30++)
    {
        Player* _e__sel_29 = List_Player_Get(p, _i_30);
        List_int_Add(_sel_29, (int)_lambda_10(_e__sel_29));
    }
    List_int* _dist_31 = List_int_New();
    for (int _i_32 = 0; _i_32 < _sel_29->count; _i_32++)
    {
        int _de = List_int_Get(_sel_29, _i_32);
        if (!List_int_Contains(_dist_31, _de)) List_int_Add(_dist_31, _de);
    }
    List_int* _ord_33 = List_int_New();
    for (int _i_34 = 0; _i_34 < _dist_31->count; _i_34++)
      List_int_Add(_ord_33, List_int_Get(_dist_31, _i_34));
    for (int _i_34 = 1; _i_34 < _ord_33->count; _i_34++)
    {
        int _otmp_36 = _ord_33->data[_i_34];
        int _j_35 = _i_34 - 1;
        while (_j_35 >= 0 && (_lambda_11(_ord_33->data[_j_35]) != _lambda_11(_otmp_36) ? (_lambda_11(_ord_33->data[_j_35]) > _lambda_11(_otmp_36)) : 0))
          { _ord_33->data[_j_35+1] = _ord_33->data[_j_35]; _j_35--; }
        _ord_33->data[_j_35+1] = _otmp_36;
    }
    int _maxv_39 = (p->count > 0) ? (int)_lambda_12(List_Player_Get(p, 0)) : 0;
    for (int _i_38 = 1; _i_38 < p->count; _i_38++)
    { int _mv = (int)_lambda_12(List_Player_Get(p, _i_38)); if (_mv > _maxv_39) _maxv_39 = _mv; }
    char* _sb1 = _cs2sx_next_buf();
    _sb1 = CS2SX_Format(_sb1, "2 %d %s %s %d %s %d", _cnt_22, CS2SX_BoolStr(_any_24), CS2SX_BoolStr(_all_26), _sum_28, ({ __auto_type _jsrc_37 = (_ord_33); int _jn = (_jsrc_37 ? _jsrc_37->count : 0); CS2SX_JOIN_PTRS(",", _jn, (const char*)CS2SX_Format(_cs2sx_next_buf(), "%d", _jsrc_37->data[_ji])); }), (p->count > 0 ? _maxv_39 : (CS2SX_ThrowNoElements(), _maxv_39)));
    const char* _ps_40 = _sb1;
    printf("%s\n", _ps_40 ? _ps_40 : "");
    CS2SX_LINE(18);
    Dict_str_int* _tdict_41 = Dict_str_int_New();
    for (int _i_42 = 0; _i_42 < p->count; _i_42++)
    {
        Player* _td_e = List_Player_Get(p, _i_42);
        Dict_str_int_Set(_tdict_41, _lambda_13(_td_e), _lambda_14(_td_e));
    }
    Dict_str_int* byScore = _tdict_41;
    CS2SX_LINE(19);
    List_Player* _where_43 = List_Player_New();
    for (int _i_44 = 0; _i_44 < p->count; _i_44++)
    {
        Player* _e__where_43 = List_Player_Get(p, _i_44);
        if (_lambda_15(_e__where_43, _i_44)) List_Player_Add(_where_43, _e__where_43);
    }
    List_str* _sel_45 = List_str_New();
    for (int _i_46 = 0; _i_46 < _where_43->count; _i_46++)
    {
        Player* _e__sel_45 = List_Player_Get(_where_43, _i_46);
        List_str_Add(_sel_45, (const char*)_lambda_16(_e__sel_45));
    }
    Player* _last_47 = NULL;
    if (p->count > 0) { _last_47 = List_Player_Get(p, p->count - 1); }
    List_str* _sel_48 = List_str_New();
    for (int _i_49 = 0; _i_49 < p->count; _i_49++)
    {
        Player* _e__sel_48 = List_Player_Get(p, _i_49);
        List_str_Add(_sel_48, (const char*)_lambda_17(_e__sel_48, _i_49));
    }
    int _minv_51 = (p->count > 0) ? (int)_lambda_18(List_Player_Get(p, 0)) : 0;
    for (int _i_50 = 1; _i_50 < p->count; _i_50++)
    { int _mv = (int)_lambda_18(List_Player_Get(p, _i_50)); if (_mv < _minv_51) _minv_51 = _mv; }
    char* _sb3 = _cs2sx_next_buf();
    _sb3 = CS2SX_Format(_sb3, "3 %d %d %s %s %s %d", Dict_str_int_Get(byScore, "Cid"), CS2SX_NN(byScore)->count, String_Join(",", _sel_45), CS2SX_NN((p->count > 0 ? _last_47 : (CS2SX_ThrowNoElements(), _last_47)))->f_Name, String_Join(",", _sel_48), (p->count > 0 ? _minv_51 : (CS2SX_ThrowNoElements(), _minv_51)));
    const char* _ps_52 = _sb3;
    printf("%s\n", _ps_52 ? _ps_52 : "");
    CS2SX_LINE(21);
    char* _sb4 = _cs2sx_next_buf();
    _sb4 = CS2SX_Format(_sb4, "%5d|%s|%s", 42, String_PadRight("ab", 4, ' '), CS2SX_FmtD((double)(3.14159), "F1"));
    char* _sb5 = _cs2sx_next_buf();
    snprintf(_sb5, CS2SX_STRBUF_SIZE, "%s%s%s", "a", "b", "c");
    char* _sb6 = _cs2sx_next_buf();
    _sb6 = CS2SX_Format(_sb6, "4 %s %s|%s %d %s %s %s", _sb4, String_Trim("  x  "), String_PadLeft("x", 3, '.'), CS2SX_ArrLen(CS2SX_NN(CS2SX_StrArr_FromList(String_Split_RemoveEmpty("a,b,,c", ",")))), String_Replace("Hello", "l", "L"), String_ToUpper("hello world"), _sb5);
    const char* _ps_53 = _sb6;
    printf("%s\n", _ps_53 ? _ps_53 : "");
    CS2SX_LINE(23);
    uint16_t* _chars_54 = CS2SX_Str16ToArray("abc");
    List_u16* _rev_55 = List_u16_New();
    for (int _i_56 = CS2SX_ArrLen(_chars_54) - 1; _i_56 >= 0; _i_56--)
      List_u16_Add(_rev_55, _chars_54[_i_56]);
    uint16_t* _chars_57 = CS2SX_Str16ToArray("abc");
    List_u16* _rev_58 = List_u16_New();
    for (int _i_59 = CS2SX_ArrLen(_chars_57) - 1; _i_59 >= 0; _i_59--)
      List_u16_Add(_rev_58, _chars_57[_i_59]);
    char* _sb7 = _cs2sx_next_buf();
    _sb7 = CS2SX_Format(_sb7, "5 %s %s %d %s %d %s %s %s %d %s", CS2SX_BoolStr((String_IndexOfChar("abc", 'b') >= 0)), CS2SX_BoolStr(String_EndsWith("abc", "bc")), String_LastIndexOfChar("a-b-c", '-'), String_Substring("Hello", 1, 3), String_CompareTo("x", "y"), CS2SX_BoolStr(String_IsNullOrWhiteSpace(" ")), String_ToLower("AbC"), CS2SX_CharRepeat('*', 3), _rev_55->count, ({ __auto_type _jl = (_rev_58); int _jn = (_jl ? _jl->count : 0); CS2SX_JOIN_PTRS("", _jn, CS2SX_CharStr(_jl->data[_ji])); }));
    const char* _ps_60 = _sb7;
    printf("%s\n", _ps_60 ? _ps_60 : "");
    CS2SX_LINE(25);
    char* _sb8 = _cs2sx_next_buf();
    _sb8 = CS2SX_Format(_sb8, "6 %d %s %s %lld %s %s %s %d %d %d %d %d %s", CLAMP(15, 0, 10), Double_ToString(pow(2, 10)), CS2SX_FmtD((double)(sqrt(2)), "F3"), llabs(-5LL), Double_ToString(MAX(3.5, 2)), Double_ToString(floor(-2.5)), Double_ToString(ceil(2.1)), ((int)rint(2.6)), CS2SX_Sign(-3), (7 / 2), (7 % 3), (-7 / 2), Double_ToString((7.0 / 2)));
    const char* _ps_61 = _sb8;
    printf("%s\n", _ps_61 ? _ps_61 : "");
    CS2SX_LINE(27);
    int bad = {0};
    char* _sb9 = _cs2sx_next_buf();
    _sb9 = CS2SX_Format(_sb9, "7 %d %s %s %d %lld %u %d %s %s %s %s %s", CS2SX_Int_Parse("42"), Double_ToString(CS2SX_Double_Parse("2.5")), CS2SX_BoolStr(CS2SX_Int_TryParse("x", &bad)), bad, LLONG_MAX, ((unsigned char)300), ((int)3.99), CS2SX_CharStr(((u16)('a' + 1))), Double_ToString(1.0 / 3), Float_ToString(0.1f), Double_ToString(100000000.0), Double_ToString(1e-7));
    const char* _ps_62 = _sb9;
    printf("%s\n", _ps_62 ? _ps_62 : "");
    CS2SX_LINE(29);
    StringBuilder* sb = StringBuilder_New(256);
    CS2SX_LINE(30);
    for (int i = 0; i < 3; i++)
    {
        CS2SX_LINE(30);
        StringBuilder_AppendChar(StringBuilder_AppendInt(sb, i), ';');
    }
    CS2SX_LINE(31);
    char* _sb10 = _cs2sx_next_buf();
    _sb10 = CS2SX_Format(_sb10, "%d-%d", 1, 2);
    StringBuilder_AppendStr(StringBuilder_AppendLine(sb, "end"), _sb10);
    CS2SX_LINE(32);
    char* _sb11 = _cs2sx_next_buf();
    _sb11 = CS2SX_Format(_sb11, "8 %s %d", String_Replace(CS2SX_NN(StringBuilder_ToString(sb)), "\n", "/"), ({ StringBuilder* _cs2sx_sbl = CS2SX_NN(sb); _cs2sx_sbl->buf ? CS2SX_Str16Len(_cs2sx_sbl->buf) : 0; }));
    const char* _ps_63 = _sb11;
    printf("%s\n", _ps_63 ? _ps_63 : "");
    CS2SX_LINE(33);
    Queue_int* q = ({ __auto_type _cfs_64 = ((int*)CS2SX_ArrFromInit((int[]){ 1, 2, 3 }, 3, sizeof(int))); Queue_int* _cf_65 = Queue_int_New(); for (int _cfi_66 = 0; _cfi_66 < CS2SX_ArrLen(_cfs_64); _cfi_66++) Queue_int_Enqueue(_cf_65, _cfs_64[_cfi_66]); _cf_65; });
    CS2SX_LINE(34);
    List_int* _list_67 = List_int_New();
    List_int_Add(_list_67, 1);
    List_int_Add(_list_67, 2);
    List_int_Add(_list_67, 3);
    Stack_int* st = ({ __auto_type _cfs_68 = (_list_67); Stack_int* _cf_69 = Stack_int_New(); for (int _cfi_70 = 0; _cfi_70 < (_cfs_68 ? _cfs_68->count : 0); _cfi_70++) Stack_int_Push(_cf_69, _cfs_68->data[_cfi_70]); _cf_69; });
    CS2SX_LINE(35);
    HashSet_int* _set_71 = HashSet_int_New();
    HashSet_int_Add(_set_71, 1);
    HashSet_int_Add(_set_71, 2);
    HashSet_int_Add(_set_71, 3);
    HashSet_int* hs = _set_71;
    CS2SX_LINE(36);
    HashSet_int_IntersectWith(hs, ({ __auto_type _cfs_72 = ((int*)CS2SX_ArrFromInit((int[]){ 2, 3, 4 }, 3, sizeof(int))); HashSet_int* _cf_73 = HashSet_int_New(); for (int _cfi_74 = 0; _cfi_74 < CS2SX_ArrLen(_cfs_72); _cfi_74++) HashSet_int_Add(_cf_73, _cfs_72[_cfi_74]); _cf_73; }));
    CS2SX_LINE(37);
    char* _sb12 = _cs2sx_next_buf();
    _sb12 = CS2SX_Format(_sb12, "9 %d %d %d %s %s %s %s", Queue_int_Peek(q), Stack_int_Peek(st), q->count, ({ __auto_type _jsrc_75 = (hs); int _jn = (_jsrc_75 ? _jsrc_75->count : 0); CS2SX_JOIN_PTRS(",", _jn, (const char*)CS2SX_Format(_cs2sx_next_buf(), "%d", _jsrc_75->data[_ji])); }), CS2SX_BoolStr(HashSet_int_Contains(hs, 1)), ({ __auto_type _jsrc_76 = (q); int _jn = (_jsrc_76 ? _jsrc_76->count : 0); CS2SX_JOIN_PTRS(",", _jn, (const char*)CS2SX_Format(_cs2sx_next_buf(), "%d", _jsrc_76->data[(_jsrc_76->head + (_ji)) % _jsrc_76->capacity])); }), ({ __auto_type _jsrc_77 = (st); int _jn = (_jsrc_77 ? _jsrc_77->count : 0); CS2SX_JOIN_PTRS(",", _jn, (const char*)CS2SX_Format(_cs2sx_next_buf(), "%d", _jsrc_77->data[_jsrc_77->count - 1 - (_ji)])); }));
    const char* _ps_78 = _sb12;
    printf("%s\n", _ps_78 ? _ps_78 : "");
    CS2SX_LINE(38);
    Dict_str_int* d = Dict_str_int_New();
    CS2SX_LINE(39);
    Dict_str_int_Set(d, "x", 1);
    CS2SX_LINE(39);
    ({ __auto_type _ic = (d); __auto_type _ik = ("x"); int _iv = Dict_str_int_Get(_ic, _ik); Dict_str_int_Set(_ic, _ik, _iv + 1); _iv; });
    CS2SX_LINE(39);
    int _ta_ok_79 = 0;
    if (!Dict_str_int_ContainsKey(d, "y")) {
        Dict_str_int_Add(d, "y", 5);
        _ta_ok_79 = 1;
    }
    _ta_ok_79;
    CS2SX_LINE(39);
    Dict_str_int_Remove(d, "y");
    CS2SX_LINE(40);
    const char* _first_80 = 0;
    if (CS2SX_DictLinq_str_int_Keys(d)->count > 0) { _first_80 = List_str_Get(CS2SX_DictLinq_str_int_Keys(d), 0); }
    __auto_type _src_81 = CS2SX_DictLinq_str_int_Values(d);
    int _sum_83 = 0;
    for (int _i_82 = 0; _i_82 < _src_81->count; _i_82++)
      _sum_83 += List_int_Get(_src_81, _i_82);
    char* _sb13 = _cs2sx_next_buf();
    _sb13 = CS2SX_Format(_sb13, "10 %d %s %d %s %d", Dict_str_int_Get(d, "x"), CS2SX_BoolStr(Dict_str_int_ContainsKey(d, "y")), d->count, (CS2SX_DictLinq_str_int_Keys(d)->count > 0 ? _first_80 : (CS2SX_ThrowNoElements(), _first_80)), _sum_83);
    const char* _ps_84 = _sb13;
    printf("%s\n", _ps_84 ? _ps_84 : "");
    CS2SX_LINE(41);
    int* arr = (int*)CS2SX_ArrFromInit((int[]){ 5, 3, 8, 1 }, 4, sizeof(int));
    CS2SX_LINE(42);
    qsort(arr, 4, sizeof(*arr), _cs2sx_cmp_int);
    CS2SX_LINE(43);
    for (int _rlo_85 = 0, _rhi_86 = (4) - 1; _rlo_85 < _rhi_86; _rlo_85++, _rhi_86--)
    {
        int _rtmp_87 = arr[_rlo_85];
        arr[_rlo_85] = arr[_rhi_86];
        arr[_rhi_86] = _rtmp_87;
    }
    /* reversed */;
    CS2SX_LINE(44);
    int _idx_88 = -1;
    for (int _ii_89 = 0; _ii_89 < 4; _ii_89++)
        if (arr[_ii_89] == 3) { _idx_88 = _ii_89; break; }
    int _sum_91 = 0;
    for (int _i_90 = 0; _i_90 < 4; _i_90++)
      _sum_91 += arr[_i_90];
    List_int* _tak_92 = List_int_New();
    for (int _i_93 = 0; _i_93 < 2 && _i_93 < 4; _i_93++)
      List_int_Add(_tak_92, arr[_i_93]);
    char* _sb14 = _cs2sx_next_buf();
    _sb14 = CS2SX_Format(_sb14, "11 %s %d %s %d %s %d", ({ __auto_type _jl = (arr); int _jn = CS2SX_ArrLen(_jl); CS2SX_JOIN_EACH(",", _jn, "%d", (int)(_jl[_ji])); }), _idx_88, CS2SX_BoolStr(({ __auto_type _ca = (arr); __auto_type _cv = (8); int _cf = 0; for (int _ci = 0; _ci < 4 && !_cf; _ci++) if (_ca[_ci] == _cv) _cf = 1; _cf; })), _sum_91, ({ __auto_type _jl = (_tak_92); int _jn = (_jl ? _jl->count : 0); CS2SX_JOIN_EACH(",", _jn, "%d", (int)(_jl->data[_ji])); }), 4);
    const char* _ps_94 = _sb14;
    printf("%s\n", _ps_94 ? _ps_94 : "");
    CS2SX_LINE(45);
    void* rnd = NULL /* Random — use CS2SX_Rand_Next() directly */;
    CS2SX_LINE(46);
    int r = CS2SX_Rand_Next(10, 20);
    CS2SX_LINE(47);
    char* _sb15 = _cs2sx_next_buf();
    _sb15 = CS2SX_Format(_sb15, "12 %s %s", CS2SX_BoolStr((r >= 10 && r < 20)), CS2SX_BoolStr(((double)CS2SX_Rand_Float() < 1.0)));
    const char* _ps_95 = _sb15;
    printf("%s\n", _ps_95 ? _ps_95 : "");
    CS2SX_LINE(48);
    List_List_int* _list_96 = List_List_int_New();
    List_int* _list_97 = List_int_New();
    List_int_Add(_list_97, 1);
    List_int_Add(_list_97, 2);
    List_List_int_Add(_list_96, _list_97);
    List_int* _list_98 = List_int_New();
    List_int_Add(_list_98, 3);
    List_List_int_Add(_list_96, _list_98);
    List_List_int* nested = _list_96;
    CS2SX_LINE(49);
    int _sum_100 = 0;
    for (int _i_99 = 0; _i_99 < nested->count; _i_99++)
      _sum_100 += (int)_lambda_19(List_List_int_Get(nested, _i_99));
    List_int* _sm_101 = List_int_New();
    for (int _i_102 = 0; _i_102 < nested->count; _i_102++)
    {
        List_int* _e__sm_101 = List_List_int_Get(nested, _i_102);
        List_int* _sub_103 = _lambda_20(_e__sm_101);
        if (_sub_103)
        {
            for (int _j_104 = 0; _j_104 < _sub_103->count; _j_104++)
                List_int_Add(_sm_101, List_int_Get(_sub_103, _j_104));
        }
    }
    char* _sb16 = _cs2sx_next_buf();
    _sb16 = CS2SX_Format(_sb16, "13 %d %d %d %s", nested->count, List_int_Get(List_List_int_Get(nested, 0), 1), _sum_100, ({ __auto_type _jl = (_sm_101); int _jn = (_jl ? _jl->count : 0); CS2SX_JOIN_EACH(",", _jn, "%d", (int)(_jl->data[_ji])); }));
    const char* _ps_105 = _sb16;
    printf("%s\n", _ps_105 ? _ps_105 : "");
    CS2SX_LINE(50);
    List__Tuple2_str_int* _list_106 = List__Tuple2_str_int_New();
    List__Tuple2_str_int_Add(_list_106, (_Tuple2_str_int){.item1 = "a", .item2 = 2});
    List__Tuple2_str_int_Add(_list_106, (_Tuple2_str_int){.item1 = "b", .item2 = 1});
    List__Tuple2_str_int* tup = _list_106;
    CS2SX_LINE(51);
    for (int _si_107 = 1; _si_107 < tup->count; _si_107++)
    {
        _Tuple2_str_int _stmp_109 = tup->data[_si_107];
        int _sj_108 = _si_107 - 1;
        while (_sj_108 >= 0 && _lambda_21(tup->data[_sj_108], _stmp_109) > 0)
        {
            tup->data[_sj_108+1] = tup->data[_sj_108];
            _sj_108--;
        }
        tup->data[_sj_108+1] = _stmp_109;
    }
    /* sorted */;
    CS2SX_LINE(52);
    char* _sb17 = _cs2sx_next_buf();
    _sb17 = CS2SX_Format(_sb17, "14 %s %d %s%d", List__Tuple2_str_int_Get(tup, 0).item1, tup->count, List__Tuple2_str_int_Get(tup, 1).item1, List__Tuple2_str_int_Get(tup, 1).item2);
    const char* _ps_110 = _sb17;
    printf("%s\n", _ps_110 ? _ps_110 : "");
    CS2SX_LINE(53);
    char* _sb18 = _cs2sx_next_buf();
    _sb18 = CS2SX_Format(_sb18, "15 %s %s %s %s %s", CS2SX_FmtD((double)(3.5), "F2"), CS2SX_FmtI((long long)(255), 32, "X"), CS2SX_FmtD((double)(0.25), "P0"), CS2SX_FmtI((long long)(1234567), 32, "N0"), CS2SX_DT_ToString(((CS2SX_DateTime)0), "yyyy"));
    const char* _ps_111 = _sb18;
    printf("%s\n", _ps_111 ? _ps_111 : "");
    CS2SX_LINE(54);
    printf("done\n");
}

void ProbeApp_Free(ProbeApp* self)
{
    if (!self) return;
    free(self);
}
