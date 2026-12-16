/* Portable, native Win32 x86 launcher. No CRT, no batch execution. */
typedef unsigned long DWORD; typedef int BOOL; typedef unsigned short WORD; typedef void* HANDLE; typedef __WCHAR_TYPE__ W;
#define API __declspec(dllimport) __stdcall
#define BAD ((HANDLE)(long)-1)
#define DIR 0x10
#define REPARSE 0x400
#define INVALID 0xffffffffUL
typedef struct {DWORD lo,hi;} FT;
typedef struct {DWORD attr; FT created,accessed,written; DWORD high,low,r0,r1; W name[260],alt[14];} FD;
typedef struct {DWORD cb; W *reserved,*desktop,*title; DWORD x,y,xs,ys,xc,yc,fill,flags; WORD show,r2; unsigned char *r3; HANDLE in,out,err;} SI;
typedef struct {HANDLE process,thread; DWORD pid,tid;} PI;
DWORD API GetModuleFileNameW(HANDLE,W*,DWORD); DWORD API GetFileAttributesW(const W*); HANDLE API FindFirstFileW(const W*,FD*); BOOL API FindNextFileW(HANDLE,FD*); BOOL API FindClose(HANDLE); BOOL API CreateProcessW(const W*,W*,void*,void*,BOOL,DWORD,void*,const W*,SI*,PI*); BOOL API CloseHandle(HANDLE); DWORD API GetLastError(void); void API ExitProcess(DWORD); int API MessageBoxW(HANDLE,const W*,const W*,unsigned int); DWORD API GetSystemDirectoryW(W*,DWORD); DWORD API WaitForSingleObject(HANDLE,DWORD); BOOL API GetExitCodeProcess(HANDLE,DWORD*);
static W root[32768],path[32768],cmd[32768],target[512],marker[512],pattern[512]; static FD fd; static SI si; static PI pi;
static int length(const W*s){int n=0;while(s[n])n++;return n;}
static void cp(W*d,const W*s){while((*d++=*s++));}
static void cat(W*d,const W*s){cp(d+length(d),s);}
static int eq(const W*a,const W*b){while(*a&&*a==*b){a++;b++;}return *a==*b;}
static int prefix(const W*a,const W*b){while(*b){if(*a++!=*b++)return 0;}return 1;}
static int file(const W*p){DWORD a=GetFileAttributesW(p);return a!=INVALID&&!(a&(DIR|REPARSE));}
static int directory(const W*p){DWORD a=GetFileAttributesW(p);return a!=INVALID&&(a&DIR)&&!(a&REPARSE);}
static int full(W*d,const W*n){if(length(root)+length(n)+1>=32768)return 0;cp(d,root);cat(d,n);return 1;}
static void error(const W*m){MessageBoxW(0,m,L"Axisore launcher",0x10);ExitProcess(1);}
static int hex(W a){return (a>=L'0'&&a<=L'9')||(a>=L'a'&&a<=L'f')||(a>=L'A'&&a<=L'F');}
static int parse(const W*n,const W*app,int v[3],int*end){int p=length(app),i,j; if(!prefix(n,app)||n[p++]!=L'_')return 0;for(i=0;i<3;i++){int val=0,count=0;while(n[p]>=L'0'&&n[p]<=L'9'){if(++count>6)return 0;val=val*10+n[p++]-L'0';}if(!count||n[p++]!=(i==2?L'_':L'.'))return 0;v[i]=val;}*end=p-1;for(j=0;j<32;j++)if(!hex(n[p+j]))return 0;return eq(n+p+32,L".exe");}
static int cmp(int*a,int*b){int i;for(i=0;i<3;i++){if(a[i]>b[i])return 1;if(a[i]<b[i])return -1;}return 0;}
static int newer(FT a,FT b){return a.hi>b.hi||(a.hi==b.hi&&a.lo>b.lo);}
void entry(void){DWORD n=GetModuleFileNameW(0,root,32768);if(!n||n>=32768)error(L"Cannot identify the launcher folder.");while(n&&root[n-1]!=L'\\')n--;if(!n)error(L"Cannot identify the launcher folder.");root[n]=0;
#ifdef SETUP
 if(!full(path,L"Organise.ps1")||!file(path))error(L"Organise.ps1 is missing. Extract the entire package.");
 if(!GetSystemDirectoryW(target,512))error(L"Cannot locate Windows PowerShell.");cat(target,L"\\WindowsPowerShell\\v1.0\\powershell.exe");if(!file(target))error(L"Windows PowerShell is not installed.");
 if(length(target)+length(path)+100>=32768)error(L"Organiser path too long.");cp(cmd,L"\"");cat(cmd,target);cat(cmd,L"\" -NoLogo -NoProfile -STA -ExecutionPolicy Bypass -File \"");cat(cmd,path);cat(cmd,L"\"");si.cb=sizeof(si);
 if(!CreateProcessW(target,cmd,0,0,0,0x10,0,root,&si,&pi))error(L"Could not start the organiser.");CloseHandle(pi.thread);CloseHandle(pi.process);ExitProcess(0);
#else
 #ifdef RX
 const W* app=L"RxRecord";const W* base=L"RxRecord_0.1.2_ee49d63f80e844bb96771e1f761cd7ca.exe";const W* repo=L"rx_repository\\data\\settings";
 #else
 const W* app=L"RadRecord";const W* base=L"RadRecord_0.1.26_591416283ba441aba1fca4006e6de941.exe";const W* repo=L"data\\settings";
 #endif
 int best[3],v[3],e,i,k,found=0,has_time=0; FT bt={0,0}; HANDLE h;
 if(!full(path,repo)||!directory(path))error(L"Put this launcher in the original application folder, next to its repository.");
 parse(base,app,best,&e);if(full(path,base)&&file(path)){cp(target,base);found=1;h=FindFirstFileW(path,&fd);if(h!=BAD){bt=fd.written;has_time=1;FindClose(h);}}
 cp(pattern,app);cat(pattern,L"_*.exe");if(!full(path,pattern))error(L"Path too long.");h=FindFirstFileW(path,&fd);
 if(h!=BAD){do{if(fd.attr&(DIR|REPARSE))continue;if(!parse(fd.name,app,v,&e))continue;if(cmp(v,best)<0)continue;
 if(eq(fd.name,base)){if(eq(target,base)){bt=fd.written;has_time=1;}continue;}
 /* Root executables with the version/UUID name are published only after the
    updater passes its preflight. Require the matching release directory too.
    Batch files are neither read nor executed. */
 cp(marker,L"releases\\");k=length(marker);for(i=0;i<length(fd.name)-4;i++)marker[k++]=fd.name[i];marker[k]=0;
 if(!full(path,marker)||!directory(path))continue;
 if(!found||cmp(v,best)>0||(cmp(v,best)==0&&(!has_time||newer(fd.written,bt)))){cp(target,fd.name);for(i=0;i<3;i++)best[i]=v[i];bt=fd.written;has_time=1;found=1;}
 }while(FindNextFileW(h,&fd));FindClose(h);}
 if(!found||!full(path,target)||!file(path))error(L"No published application executable found. Restore the active executable or run the appropriate updater.");
 if(length(path)+3>=32768)error(L"Application path too long.");cp(cmd,L"\"");cat(cmd,path);cat(cmd,L"\"");si.cb=sizeof(si);
 if(!CreateProcessW(path,cmd,0,0,0,0,0,root,&si,&pi))error(L"The application could not be started. Check its runtime and installation files.");CloseHandle(pi.thread);CloseHandle(pi.process);ExitProcess(0);
#endif
}
