#include <stdlib.h>
#include "_generics.h"
#include "Program.h"

static const char* Shape__boxstr(void* b) { return Shape_ToString(((CS2SX_Box*)b)->v.i); }
const CS2SX_ClassInfo Shape_BoxInfo = { "Shape", NULL, Shape__boxstr };
static const char* Access__boxstr(void* b) { return Access_ToString(((CS2SX_Box*)b)->v.i); }
const CS2SX_ClassInfo Access_BoxInfo = { "Access", NULL, Access__boxstr };
static Animal_vtable Animal_vtable_instance =
{
    .RecPrintMembers = (const char*(*)(void*))Animal_RecPrintMembers,
    .RecKind = (int(*)(void*))Animal_RecKind,
};

void Animal_Ctor(Animal* self, const char* Name)
{
    CS2SX_TRACE("Animal..ctor", "Program.cs");
    CS2SX_LINE(9);
    CS2SX_STR_STORE(self->f_Name, Name);
}

Animal* Animal_New(const char* Name)
{
    Animal* self = (Animal*)calloc(1, sizeof(Animal));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Animal__Destroy;
    self->_gc = Animal_Gc;
    self->_class = &Animal_ClassInfo;
    self->vtable = &Animal_vtable_instance;
    Animal_Ctor(self, Name);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Animal_Free);
    return self;
}

int Animal_op_eq(Animal* recA, Animal* recB)
{
    return ((const void*)(recA) == (const void*)(recB)) || (!(recA == NULL) && Animal_Equals(CS2SX_NN(recA), recB));
}

int Animal_op_ne(Animal* recA, Animal* recB)
{
    return !(Animal_op_eq(recA, recB));
}

void Animal_Deconstruct(Animal* self, const char** recDName)
{
    CS2SX_TRACE("Animal.Deconstruct", "Program.cs");
    CS2SX_LINE(9);
    *recDName = self->f_Name;
}

const char* Animal_RecPrintMembers(Animal* self)
{
    CS2SX_TRACE("Animal.RecPrintMembers", "Program.cs");
    CS2SX_LINE(9);
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "Name = %s", self->f_Name);
    return _sb0;
}

const char* Animal_ToString(Animal* self)
{
    CS2SX_TRACE("Animal.ToString", "Program.cs");
    CS2SX_LINE(9);
    const char* recM = self->vtable->RecPrintMembers(self);
    CS2SX_LINE(9);
    return (CS2SX_Str16Len(CS2SX_NN(recM)) == 0 ? "Animal { }" : ({ char* _sb1 = _cs2sx_next_buf(); _sb1 = CS2SX_Format(_sb1, "Animal { %s }", recM); _sb1; }));
}

int Animal_RecKind(Animal* self)
{
    CS2SX_TRACE("Animal.RecKind", "Program.cs");
    CS2SX_LINE(9);
    return 1;
}

int Animal_Equals(Animal* self, Animal* recO)
{
    CS2SX_TRACE("Animal.Equals", "Program.cs");
    CS2SX_LINE(9);
    return !(recO == NULL) && self->vtable->RecKind(self) == ({ __auto_type _cs2sx_r = CS2SX_NN(recO); _cs2sx_r->vtable->RecKind(_cs2sx_r); }) && CS2SX_strcmp_safe(self->f_Name, CS2SX_NN(recO)->f_Name) == 0;
}

const CS2SX_ClassInfo Animal_ClassInfo = { "Animal", NULL, (const char* (*)(void*))Animal_ToString };

void Animal_Gc(void* _self, CS2SX_GcVisit visit)
{
    Animal* self = (Animal*)_self; (void)self;
}

static void Animal_GcDyn(void* self, CS2SX_GcVisit visit) { ((Animal*)self)->_gc(self, visit); }
const CS2SX_GcKind Animal_GcKind = { offsetof(Animal, _rc), Animal_GcDyn, (CS2SX_FreeFn)Animal_Free };

void Animal__Destroy(Animal* self)
{
    CS2SX_StrDrop(self->f_Name); self->f_Name = NULL;
}

void Animal_Free(Animal* self)
{
    if (!self) return;
    Animal* _o = (Animal*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Animal_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Animal* Animal_Retain(Animal* self)
{
    if (self) ((Animal*)self)->_rc++;
    return self;
}

static Animal_vtable Dog_vtable_instance;

void Dog_Ctor(Dog* self, const char* Name, int Age)
{
    CS2SX_TRACE("Dog..ctor", "Program.cs");
    Animal_Ctor((Animal*)self, Name);
    CS2SX_LINE(10);
    self->f_Age = Age;
}

Dog* Dog_New(const char* Name, int Age)
{
    Dog* self = (Dog*)calloc(1, sizeof(Dog));
    if (!self) return NULL;
    self->base._rc = 1;
    self->base._dtor = (void (*)(void*))Dog__Destroy;
    self->base._gc = Dog_Gc;
    self->base._class = &Dog_ClassInfo;
    self->base.vtable = &Dog_vtable_instance;
    Dog_Ctor(self, Name, Age);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Dog_Free);
    return self;
}

int Dog_op_eq(Dog* recA, Dog* recB)
{
    return ((const void*)(recA) == (const void*)(recB)) || (!(recA == NULL) && Dog_Equals(CS2SX_NN(recA), recB));
}

int Dog_op_ne(Dog* recA, Dog* recB)
{
    return !(Dog_op_eq(recA, recB));
}

const char* Dog_Sound(Dog* self)
{
    CS2SX_TRACE("Dog.Sound", "Program.cs");
    CS2SX_LINE(10);
    return "Wuff";
}

void Dog_Deconstruct(Dog* self, const char** recDName, int* recDAge)
{
    CS2SX_TRACE("Dog.Deconstruct", "Program.cs");
    CS2SX_LINE(10);
    *recDName = self->base.f_Name;
    CS2SX_LINE(10);
    *recDAge = self->f_Age;
}

const char* Dog_RecPrintMembers(Dog* self)
{
    CS2SX_TRACE("Dog.RecPrintMembers", "Program.cs");
    CS2SX_LINE(10);
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "%s, Age = %d", Animal_RecPrintMembers(((Animal*)self)), self->f_Age);
    return _sb0;
}

const char* Dog_ToString(Dog* self)
{
    CS2SX_TRACE("Dog.ToString", "Program.cs");
    CS2SX_LINE(10);
    const char* recM = self->base.vtable->RecPrintMembers(self);
    CS2SX_LINE(10);
    return (CS2SX_Str16Len(CS2SX_NN(recM)) == 0 ? "Dog { }" : ({ char* _sb1 = _cs2sx_next_buf(); _sb1 = CS2SX_Format(_sb1, "Dog { %s }", recM); _sb1; }));
}

int Dog_RecKind(Dog* self)
{
    CS2SX_TRACE("Dog.RecKind", "Program.cs");
    CS2SX_LINE(10);
    return 2;
}

int Dog_Equals(Dog* self, Dog* recO)
{
    CS2SX_TRACE("Dog.Equals", "Program.cs");
    CS2SX_LINE(10);
    return !(recO == NULL) && Animal_Equals(((Animal*)self), (Animal*)recO) && self->f_Age == CS2SX_NN(recO)->f_Age;
}

const CS2SX_ClassInfo Dog_ClassInfo = { "Dog", &Animal_ClassInfo, (const char* (*)(void*))Dog_ToString };

void Dog_Gc(void* _self, CS2SX_GcVisit visit)
{
    Dog* self = (Dog*)_self; (void)self;
    Animal_Gc(_self, visit);
}

void Dog__Destroy(Dog* self)
{
    Animal__Destroy((Animal*)self);
}

void Dog_Free(Dog* self)
{
    if (!self) return;
    Animal* _o = (Animal*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Animal_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Dog* Dog_Retain(Dog* self)
{
    if (self) ((Animal*)self)->_rc++;
    return self;
}

static Animal_vtable Dog_vtable_instance =
{
    .Sound = (const char*(*)(void*))Dog_Sound,
    .RecPrintMembers = (const char*(*)(void*))Dog_RecPrintMembers,
    .RecKind = (int(*)(void*))Dog_RecKind,
};

const CS2SX_TypeInfo CS2SX_TI_GameOverException = { "GameOverException", &CS2SX_TI_Exception, "Exception of type 'GameOverException' was thrown." };

void GameOverException_Ctor(GameOverException* self, int score)
{
    CS2SX_TRACE("GameOverException..ctor", "Program.cs");
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "Game over at %d", score);
    CS2SX_Exc_Init((Exception*)(self), _sb0, NULL, NULL);
    CS2SX_LINE(15);
    self->f_Score = score;
}

GameOverException* GameOverException_New(int score)
{
    GameOverException* self = (GameOverException*)calloc(1, sizeof(GameOverException));
    if (!self) return NULL;
    self->base._rc = 1;
    ((Exception*)self)->_type = &CS2SX_TI_GameOverException;
    GameOverException_Ctor(self, score);
    return self;
}

void GameOverException_Free(GameOverException* self)
{
    if (!self) return;
    Exception_Free((Exception*)self);
}

void Counter_Ctor(Counter* self)
{
    CS2SX_TRACE("Counter..ctor", "Program.cs");
}

Counter* Counter_New(void)
{
    Counter* self = (Counter*)calloc(1, sizeof(Counter));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Counter__Destroy;
    self->_gc = Counter_Gc;
    self->_class = &Counter_ClassInfo;
    Counter_Ctor(self);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Counter_Free);
    return self;
}

Counter* Counter_op_add(Counter* c, int n)
{
    CS2SX_LINE(24);
    for (int i = 0; i < n; i++)
    {
        CS2SX_LINE(24);
        Counter_Inc(CS2SX_NN(c));
    }
    CS2SX_LINE(24);
    return c;
}

void Counter_Inc(Counter* self)
{
    CS2SX_TRACE("Counter.Inc", "Program.cs");
    CS2SX_LINE(23);
    ({ int _pi = Counter_get_Value((Counter*)self); Counter_set_Value((Counter*)self, _pi + 1); _pi; });
}

const CS2SX_ClassInfo Counter_ClassInfo = { "Counter", NULL, NULL };

void Counter_Gc(void* _self, CS2SX_GcVisit visit)
{
    Counter* self = (Counter*)_self; (void)self;
    if (visit) visit((void*)self->f_Changed, &CS2SX_Delegate_GcKind);
    else if (self->f_Changed) { void* _o = (void*)self->f_Changed; self->f_Changed = NULL; ((void (*)(void*))CS2SX_Delegate_Release)(_o); }
}

static void Counter_GcDyn(void* self, CS2SX_GcVisit visit) { ((Counter*)self)->_gc(self, visit); }
const CS2SX_GcKind Counter_GcKind = { offsetof(Counter, _rc), Counter_GcDyn, (CS2SX_FreeFn)Counter_Free };

void Counter__Destroy(Counter* self)
{
    if (self->f_Changed) { CS2SX_Delegate_Release(self->f_Changed); self->f_Changed = NULL; }
}

void Counter_Free(Counter* self)
{
    if (!self) return;
    Counter* _o = (Counter*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Counter_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Counter* Counter_Retain(Counter* self)
{
    if (self) ((Counter*)self)->_rc++;
    return self;
}

int Counter_get_Value(Counter* self)
{
    return self->f_v;
}

void Counter_set_Value(Counter* self, int value)
{
    CS2SX_TRACE("Counter.set_Value", "Program.cs");
    CS2SX_LINE(22);
    self->f_v = value;
    CS2SX_LINE(22);
    (self->f_Changed != NULL ? Action_int_Invoke(self->f_Changed, self->f_v) : (void)0);
}

// ── Struct: Money ────────────────────────────────────────
Money Money_New(long long c)
{
    Money _self_value = {0};
    Money* self = &_self_value;
    CS2SX_LINE(30);
    self->Cents = c;
    return _self_value;
}

int Money_CompareTo(Money* self, Money o)
{
    return ({ __auto_type _cmp_a = (self->Cents); __auto_type _cmp_b = (o.Cents); (_cmp_a > _cmp_b) - (_cmp_a < _cmp_b); });
}

const char* Money_ToString(Money* self)
{
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "%lld.%s", (self->Cents / 100), CS2SX_FmtI((long long)((self->Cents % 100)), 64, "D2"));
    return _sb0;
}

Money Money_op_add(Money a, Money b)
{
    return Money_New(a.Cents + b.Cents);
}

int Money_op_gt(Money a, Money b)
{
    return a.Cents > b.Cents;
}

int Money_op_lt(Money a, Money b)
{
    return a.Cents < b.Cents;
}

int Money_Equals(Money a, Money b)
{
    return memcmp(&a, &b, sizeof(Money)) == 0;
}

const char* Ext_Twice(const char* s)
{
    CS2SX_TRACE("Ext.Twice", "Program.cs");
    CS2SX_LINE(40);
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "%s%s", s, s);
    return _sb0;
}

int Ext_SumAll(List_int* xs)
{
    CS2SX_TRACE("Ext.SumAll", "Program.cs");
    CS2SX_LINE(41);
    int s = 0;
    CS2SX_LINE(41);
    for (int _i_x = 0; _i_x < (int)(xs->count); _i_x++)
    {
        int x = List_int_Get(xs, _i_x);
        s += x;
    }
    CS2SX_LINE(41);
    return s;
}

int Res_Open;
void Res_Ctor(Res* self)
{
    CS2SX_TRACE("Res..ctor", "Program.cs");
    CS2SX_LINE(47);
    Res_Open++;
}

Res* Res_New(void)
{
    Res* self = (Res*)calloc(1, sizeof(Res));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Res__Destroy;
    self->_gc = Res_Gc;
    self->_class = &Res_ClassInfo;
    Res_Ctor(self);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Res_Free);
    return self;
}

void Res_Dispose(Res* self)
{
    CS2SX_TRACE("Res.Dispose", "Program.cs");
    CS2SX_LINE(48);
    Res_Open--;
}

const CS2SX_ClassInfo Res_ClassInfo = { "Res", NULL, NULL };

void Res_Gc(void* _self, CS2SX_GcVisit visit)
{
    Res* self = (Res*)_self; (void)self;
}

static void Res_GcDyn(void* self, CS2SX_GcVisit visit) { ((Res*)self)->_gc(self, visit); }
const CS2SX_GcKind Res_GcKind = { offsetof(Res, _rc), Res_GcDyn, (CS2SX_FreeFn)Res_Free };

void Res__Destroy(Res* self)
{
}

void Res_Free(Res* self)
{
    if (!self) return;
    Res* _o = (Res*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Res_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Res* Res_Retain(Res* self)
{
    if (self) ((Res*)self)->_rc++;
    return self;
}

void ProbeApp_Init(ProbeApp* self)
{
    if (!self) return;
    ((SwitchApp*)self)->OnInit = (void(*)(SwitchApp*))ProbeApp_OnInit;
}

const char* ProbeApp_Describe(void* o)
{
    CS2SX_TRACE("ProbeApp.Describe", "Program.cs");
    CS2SX_LINE(53);
    return ({ __auto_type _sw_0 = (o); int i = {0}; const char* s = {0}; ((((CS2SX_Obj_Is(_sw_0, &CS2SX_Box_Int32)) ? (i = ((int)((CS2SX_Box*)(_sw_0))->v.i), 1) : 0) && i > 10) ? ({ char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "big %d", i); _sb0; }) : (((CS2SX_Obj_Is(_sw_0, &CS2SX_Box_Int32)) ? (i = ((int)((CS2SX_Box*)(_sw_0))->v.i), 1) : 0) ? ({ char* _sb1 = _cs2sx_next_buf();
    _sb1 = CS2SX_Format(_sb1, "int %d", i); _sb1; }) : (((CS2SX_Obj_Is(_sw_0, &CS2SX_Box_String)) ? (s = ((CS2SX_Box*)(_sw_0))->v.s, 1) : 0) ? ({ char* _sb2 = _cs2sx_next_buf();
    _sb2 = CS2SX_Format(_sb2, "str %d", CS2SX_Str16Len(CS2SX_NN(s))); _sb2; }) : (_sw_0 == NULL ? "null" : "other")))); });
}

_Tuple2_int_int ProbeApp_MinMax(int* a)
{
    CS2SX_TRACE("ProbeApp.MinMax", "Program.cs");
    CS2SX_LINE(62);
    int _minv_2 = (CS2SX_ArrLen(a) > 0) ? a[0] : 0;
    for (int _i_1 = 1; _i_1 < CS2SX_ArrLen(a); _i_1++)
      if (a[_i_1] < _minv_2) _minv_2 = a[_i_1];
    int _maxv_4 = (CS2SX_ArrLen(a) > 0) ? a[0] : 0;
    for (int _i_3 = 1; _i_3 < CS2SX_ArrLen(a); _i_3++)
      if (a[_i_3] > _maxv_4) _maxv_4 = a[_i_3];
    return (_Tuple2_int_int){.item1 = (CS2SX_ArrLen(a) > 0 ? _minv_2 : (CS2SX_ThrowNoElements(), _minv_2)), .item2 = (CS2SX_ArrLen(a) > 0 ? _maxv_4 : (CS2SX_ThrowNoElements(), _maxv_4))};
}

int ProbeApp_Fib(int n)
{
    CS2SX_TRACE("ProbeApp.Fib", "Program.cs");
    CS2SX_LINE(64);
    return ProbeApp_Fib__Go(n);
}

struct _cap_0
{
    CS2SX_Env _hdr;
    __Ref_int* seen;
};

static void _lambda_0(void* _env, int v)
{
    CS2SX_TRACE("ProbeApp.<lambda>", "Program.cs");
    struct _cap_0* _c = (struct _cap_0*)_env;
    __Ref_int* seen = _c->seen;
    seen->f_V += v;
}

static void _envdtor_0(void* _e)
{
    struct _cap_0* _c = (struct _cap_0*)_e;
    CS2SX_ReleaseLater((void*)_c->seen, (CS2SX_FreeFn)__Ref_int_Free);
}

static void _envgc_0(void* _e, CS2SX_GcVisit visit)
{
    struct _cap_0* _c = (struct _cap_0*)_e;
    if (visit) visit((void*)_c->seen, &__Ref_int_GcKind);
    else if (_c->seen) { void* _o = (void*)_c->seen; _c->seen = NULL; ((CS2SX_FreeFn)__Ref_int_Free)(_o); }
    (void)_c; (void)visit;
}

struct _cap_2
{
    CS2SX_Env _hdr;
    int x;
};

static int _lambda_2(void* _env, int y)
{
    CS2SX_TRACE("ProbeApp.<lambda>", "Program.cs");
    struct _cap_2* _c = (struct _cap_2*)_env;
    int x = _c->x;
    return x + y;
}

static Func_int_int_t _lambda_1(void* _env, int x)
{
    CS2SX_TRACE("ProbeApp.<lambda>", "Program.cs");
    (void)_env;
    struct _cap_2* _env_2 = CS2SX_ENV_NEW(struct _cap_2);
    _env_2->x = x;
    return CS2SX_Delegate_New((void*)_lambda_2, _env_2, 1);
}

static CS2SX_Delegate _dg_1 = CS2SX_DELEGATE_STATIC(_lambda_1);

void ProbeApp_OnInit(ProbeApp* self)
{
    CS2SX_TRACE("ProbeApp.OnInit", "Program.cs");
    CS2SX_LINE(68);
    char* _sb3 = _cs2sx_next_buf();
    _sb3 = CS2SX_Format(_sb3, "1 %s|%s|%s|%s|%s", ProbeApp_Describe(CS2SX_Box_I(&CS2SX_Box_Int32, (long long)(42))), ProbeApp_Describe(CS2SX_Box_I(&CS2SX_Box_Int32, (long long)(3))), ProbeApp_Describe(CS2SX_Box_Str("abc")), ProbeApp_Describe(NULL), ProbeApp_Describe(CS2SX_Box_D(&CS2SX_Box_Double, (double)(2.5))));
    const char* _ps_5 = _sb3;
    printf("%s\n", _ps_5 ? _ps_5 : "");
    CS2SX_LINE(69);
    Shape sh = Shape_Square;
    CS2SX_LINE(70);
    const char* label = (sh == Shape_Circle ? "rund" : (sh == Shape_Square ? "eckig" : "?"));
    CS2SX_LINE(71);
    char* _sb4 = _cs2sx_next_buf();
    _sb4 = CS2SX_Format(_sb4, "2 %s %d %d", label, ((int)Shape_Triangle), CS2SX_ArrLen(CS2SX_NN((Shape*)CS2SX_ArrFromInit((Shape[]){ Shape_Circle, Shape_Square, Shape_Triangle }, 3, sizeof(Shape)))));
    const char* _ps_6 = _sb4;
    printf("%s\n", _ps_6 ? _ps_6 : "");
    CS2SX_LINE(72);
    Access acc = Access_Read | Access_Write;
    CS2SX_LINE(73);
    char* _sb5 = _cs2sx_next_buf();
    _sb5 = CS2SX_Format(_sb5, "3 %s %s %s", Access_ToString(acc), CS2SX_BoolStr((((acc) & (Access_Write)) == (Access_Write))), CS2SX_BoolStr(((acc & Access_Exec) == 0)));
    const char* _ps_7 = _sb5;
    printf("%s\n", _ps_7 ? _ps_7 : "");
    CS2SX_LINE(74);
    Animal* a = (Animal*)(Dog_New("Bello", 3));
    CS2SX_LINE(75);
    Dog* dg = ((Dog*)CS2SX_Obj_Cast(a, &Dog_ClassInfo));
    CS2SX_LINE(76);
    Dog* d2 = Dog_New(CS2SX_NN(dg)->base.f_Name, 4);
    CS2SX_LINE(77);
    char* _sb6 = _cs2sx_next_buf();
    _sb6 = CS2SX_Format(_sb6, "4 %s %d %s %s", a->vtable->Sound(a), d2->f_Age, CS2SX_BoolStr((Dog_op_eq(d2, Dog_New("Bello", 4)))), CS2SX_Obj_ToString((void*)(d2)));
    const char* _ps_8 = _sb6;
    printf("%s\n", _ps_8 ? _ps_8 : "");
    CS2SX_LINE(78);
    {
        CS2SX_ExFrame _exf_9;
        CS2SX_ExPush(&_exf_9);
        if (setjmp(_exf_9.buf) == 0)
        {
            CS2SX_LINE(78);
            CS2SX_Throw((Exception*)(GameOverException_New(99)));
            CS2SX_ExPop(&_exf_9);
        }
        else
        {
            Exception* _exf_9_ex = _exf_9.ex;
            if (CS2SX_Exc_Is(_exf_9_ex, &CS2SX_TI_GameOverException) && ({ GameOverException* e = (GameOverException*)_exf_9_ex; (void)e; (CS2SX_NN(e)->f_Score > 50); }))
            {
                GameOverException* e = (GameOverException*)_exf_9_ex;
                CS2SX_LINE(79);
                char* _sb7 = _cs2sx_next_buf();
                _sb7 = CS2SX_Format(_sb7, "5 %s %d", ((Exception*)(e))->f_Message, CS2SX_NN(e)->f_Score);
                const char* _ps_10 = _sb7;
                printf("%s\n", _ps_10 ? _ps_10 : "");
            }
            else CS2SX_Throw(_exf_9_ex);
        }
    }
    CS2SX_LINE(80);
    int volatile fin = 0;
    CS2SX_LINE(81);
    {
        CS2SX_ExFrame _exf_11;
        CS2SX_ExPush(&_exf_11);
        if (setjmp(_exf_11.buf) == 0)
        {
            CS2SX_LINE(81);
            {
                Exception* _exf_12_pending = NULL;
                CS2SX_ExFrame _exf_12;
                CS2SX_ExPush(&_exf_12);
                if (setjmp(_exf_12.buf) == 0)
                {
                    CS2SX_LINE(81);
                    CS2SX_Throw((Exception*)(CS2SX_Exc_New(&CS2SX_TI_InvalidOperationException, "x", NULL, NULL)));
                    CS2SX_ExPop(&_exf_12);
                }
                else
                {
                    Exception* _exf_12_ex = _exf_12.ex;
                    _exf_12_pending = _exf_12_ex;
                }
                {
                    CS2SX_LINE(81);
                    fin++;
                }
                if (_exf_12_pending) CS2SX_Throw(_exf_12_pending);
            }
            CS2SX_ExPop(&_exf_11);
        }
        else
        {
            Exception* _exf_11_ex = _exf_11.ex;
            if (CS2SX_Exc_Is(_exf_11_ex, &CS2SX_TI_InvalidOperationException))
            {
                CS2SX_LINE(82);
                fin += 10;
                Exception_Free(_exf_11_ex);
            }
            else CS2SX_Throw(_exf_11_ex);
        }
    }
    CS2SX_LINE(83);
    char* _sb8 = _cs2sx_next_buf();
    _sb8 = CS2SX_Format(_sb8, "6 %d", fin);
    const char* _ps_13 = _sb8;
    printf("%s\n", _ps_13 ? _ps_13 : "");
    CS2SX_LINE(84);
    Counter* c = Counter_New();
    CS2SX_LINE(84);
    __Ref_int* seen = __Ref_int_New(0);
    CS2SX_LINE(85);
    struct _cap_0* _env_0 = CS2SX_ENV_NEW(struct _cap_0);
    _env_0->seen = seen; ((void* (*)(void*))__Ref_int_Retain)((void*)_env_0->seen);
    _env_0->_hdr._dtor = _envdtor_0;
    _env_0->_hdr._gc = _envgc_0;
    CS2SX_RC_STORE(CS2SX_Delegate_Retain, CS2SX_Delegate_Release, CS2SX_NN(c)->f_Changed, CS2SX_Delegate_Combine(CS2SX_NN(c)->f_Changed, CS2SX_Delegate_New((void*)_lambda_0, _env_0, 1)));
    CS2SX_LINE(86);
    c = Counter_op_add(c, 3);
    CS2SX_LINE(87);
    char* _sb9 = _cs2sx_next_buf();
    _sb9 = CS2SX_Format(_sb9, "7 %d %d", Counter_get_Value(CS2SX_NN(c)), seen->f_V);
    const char* _ps_14 = _sb9;
    printf("%s\n", _ps_14 ? _ps_14 : "");
    CS2SX_LINE(88);
    Money m = Money_op_add(Money_New(150), Money_New(275));
    CS2SX_LINE(89);
    List_Money* _list_15 = List_Money_New();
    List_Money_Add(_list_15, Money_New(5));
    List_Money_Add(_list_15, m);
    List_Money_Add(_list_15, Money_New(100));
    List_Money* list = _list_15;
    CS2SX_LINE(90);
    for (int _si_16 = 1; _si_16 < list->count; _si_16++)
    {
        Money _stmp_18 = list->data[_si_16];
        int _sj_17 = _si_16 - 1;
        while (_sj_17 >= 0 && ({ Money _sa = list->data[_sj_17]; Money_CompareTo(&_sa, _stmp_18); }) > 0)
        {
            list->data[_sj_17+1] = list->data[_sj_17];
            _sj_17--;
        }
        list->data[_sj_17+1] = _stmp_18;
    }
    /* sorted */;
    CS2SX_LINE(91);
    char* _sb10 = _cs2sx_next_buf();
    _sb10 = CS2SX_Format(_sb10, "8 %s %s %s %s", ({ __auto_type _ts = (m); Money_ToString(&_ts); }), CS2SX_BoolStr((Money_op_gt(m, Money_New(400)))), ({ __auto_type _ts = (List_Money_Get(list, 0)); Money_ToString(&_ts); }), ({ __auto_type _ts = (List_Money_Get(list, 2)); Money_ToString(&_ts); }));
    const char* _ps_19 = _sb10;
    printf("%s\n", _ps_19 ? _ps_19 : "");
    CS2SX_LINE(92);
    __auto_type _tup_20 = ProbeApp_MinMax((int*)CS2SX_ArrFromInit((int[]){ 4, 9, 1 }, 3, sizeof(int)));
    int lo = _tup_20.item1;
    int hi = _tup_20.item2;
    CS2SX_LINE(93);
    char* _sb11 = _cs2sx_next_buf();
    _sb11 = CS2SX_Format(_sb11, "9 %d %d %d %s %d", lo, hi, ProbeApp_Fib(10), Ext_Twice("ab"), Ext_SumAll(({ __auto_type _cfs_21 = ((int*)CS2SX_ArrFromInit((int[]){ 1, 2, 3 }, 3, sizeof(int))); List_int* _cf_22 = List_int_New(); for (int _cfi_23 = 0; _cfi_23 < CS2SX_ArrLen(_cfs_21); _cfi_23++) List_int_Add(_cf_22, _cfs_21[_cfi_23]); _cf_22; })));
    const char* _ps_24 = _sb11;
    printf("%s\n", _ps_24 ? _ps_24 : "");
    CS2SX_LINE(94);
    {
        Res* r = Res_New();
        {
            CS2SX_LINE(94);
            char* _sb12 = _cs2sx_next_buf();
            _sb12 = CS2SX_Format(_sb12, "10 %d", Res_Open);
            const char* _ps_25 = _sb12;
            printf("%s", _ps_25 ? _ps_25 : "");
        }
        if (r) Res_Dispose((Res*)r);
    }
    CS2SX_LINE(95);
    char* _sb13 = _cs2sx_next_buf();
    _sb13 = CS2SX_Format(_sb13, " %d", Res_Open);
    const char* _ps_26 = _sb13;
    printf("%s\n", _ps_26 ? _ps_26 : "");
    CS2SX_LINE(96);
    const char* maybe = NULL;
    CS2SX_LINE(97);
    char* _sb14 = _cs2sx_next_buf();
    _sb14 = CS2SX_Format(_sb14, "11 %d %s %s", (({ __auto_type _nc_27 = (maybe != NULL ? ((Nullable_int){ CS2SX_Str16Len(maybe), 1 }) : ((Nullable_int){0})); ((_nc_27).has ? (_nc_27).value : (-1)); })), CS2SX_BoolStr((maybe == NULL)), CS2SX_BoolStr((!(maybe == NULL))));
    const char* _ps_28 = _sb14;
    printf("%s\n", _ps_28 ? _ps_28 : "");
    CS2SX_LINE(98);
    Dict_str_int* _dict_29 = Dict_str_int_New();
    Dict_str_int_Set(_dict_29, "a", 1);
    Dict_str_int_Set(_dict_29, "b", 2);
    Dict_str_int* dict = _dict_29;
    CS2SX_LINE(99);
    for (int _i_decon_dict = 0; _i_decon_dict < (int)(dict->count); _i_decon_dict++)
    {
        const char* k = dict->keys[_i_decon_dict];
        int v = dict->vals[_i_decon_dict];
        char* _sb15 = _cs2sx_next_buf();
        _sb15 = CS2SX_Format(_sb15, "%s%d", k, v);
        const char* _ps_30 = _sb15;
        printf("%s", _ps_30 ? _ps_30 : "");
    }
    CS2SX_LINE(100);
    printf(" 12\n");
    CS2SX_LINE(101);
    const char* cmd = "stop";
    CS2SX_LINE(102);
    switch (0) { default:
        const char* _swstr_tmp_31 = cmd;
        if (CS2SX_strcmp_safe(_swstr_tmp_31, "go") == 0)
        {
            CS2SX_LINE(102);
            printf("13 go\n");
        }
        else if (CS2SX_strcmp_safe(_swstr_tmp_31, "stop") == 0 || CS2SX_strcmp_safe(_swstr_tmp_31, "halt") == 0)
        {
            CS2SX_LINE(102);
            printf("13 stop\n");
        }
        else
        {
            CS2SX_LINE(102);
            printf("13 ?\n");
        }
    }
    CS2SX_LINE(103);
    const int grid__d0 = 2; (void)grid__d0;
    const int grid__d1 = 3; (void)grid__d1;
    int* grid = (int*)calloc(grid__d0*grid__d1, sizeof(int));
    CS2SX_LINE(104);
    grid[(1) * 3 + (2)] = 7;
    CS2SX_LINE(105);
    char* _sb16 = _cs2sx_next_buf();
    _sb16 = CS2SX_Format(_sb16, "14 %d %d %d %d", grid[(1) * 3 + (2)], ({ int _gd = (0); (_gd == 0 ? grid__d0 : ((_gd == 1 ? grid__d1 : (CS2SX_ThrowNew(&CS2SX_TI_IndexOutOfRangeException, NULL), 0)))); }), ({ int _gd = (1); (_gd == 0 ? grid__d0 : ((_gd == 1 ? grid__d1 : (CS2SX_ThrowNew(&CS2SX_TI_IndexOutOfRangeException, NULL), 0)))); }), grid__d0*grid__d1);
    const char* _ps_32 = _sb16;
    printf("%s\n", _ps_32 ? _ps_32 : "");
    CS2SX_LINE(106);
    Func_int_Func_int_int_t_t adder = (&_dg_1);
    CS2SX_LINE(107);
    char* _sb17 = _cs2sx_next_buf();
    _sb17 = CS2SX_Format(_sb17, "15 %d", Func_int_int_Invoke(Func_int_Func_int_int_t_Invoke(adder, 3), 4));
    const char* _ps_33 = _sb17;
    printf("%s\n", _ps_33 ? _ps_33 : "");
    CS2SX_LINE(108);
    printf("done\n");
}

int ProbeApp_Fib__Go(int k)
{
    CS2SX_TRACE("ProbeApp.Fib__Go", "Program.cs");
    CS2SX_LINE(111);
    return (k < 2 ? k : ProbeApp_Fib__Go(k - 1) + ProbeApp_Fib__Go(k - 2));
}

void ProbeApp_Free(ProbeApp* self)
{
    if (!self) return;
    free(self);
}

void __Ref_int_Ctor(__Ref_int* self, int v)
{
    CS2SX_TRACE("__Ref_int..ctor", "Program.cs");
    CS2SX_LINE(114);
    self->f_V = v;
}

__Ref_int* __Ref_int_New(int v)
{
    __Ref_int* self = (__Ref_int*)calloc(1, sizeof(__Ref_int));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))__Ref_int__Destroy;
    self->_gc = __Ref_int_Gc;
    self->_class = &__Ref_int_ClassInfo;
    __Ref_int_Ctor(self, v);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)__Ref_int_Free);
    return self;
}

const CS2SX_ClassInfo __Ref_int_ClassInfo = { "__Ref_int", NULL, NULL };

void __Ref_int_Gc(void* _self, CS2SX_GcVisit visit)
{
    __Ref_int* self = (__Ref_int*)_self; (void)self;
}

static void __Ref_int_GcDyn(void* self, CS2SX_GcVisit visit) { ((__Ref_int*)self)->_gc(self, visit); }
const CS2SX_GcKind __Ref_int_GcKind = { offsetof(__Ref_int, _rc), __Ref_int_GcDyn, (CS2SX_FreeFn)__Ref_int_Free };

void __Ref_int__Destroy(__Ref_int* self)
{
}

void __Ref_int_Free(__Ref_int* self)
{
    if (!self) return;
    __Ref_int* _o = (__Ref_int*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &__Ref_int_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

__Ref_int* __Ref_int_Retain(__Ref_int* self)
{
    if (self) ((__Ref_int*)self)->_rc++;
    return self;
}
