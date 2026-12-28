// Declarations of ours after Apple's pages, just what SignIn.mm uses, so that clang can read it without a Mac. Never in a build.
#pragma once
typedef bool BOOL;
typedef long NSInteger;
typedef unsigned long NSUInteger;
typedef NSUInteger NSStringEncoding;
#define YES __objc_yes
#define NO __objc_no
#define nil nullptr
enum : NSStringEncoding { NSUTF8StringEncoding = 4 };

@protocol NSObject
- (BOOL)isKindOfClass:(Class)kind;
- (instancetype)retain __attribute__((ns_returns_retained));
- (oneway void)release;
- (instancetype)autorelease;
@end
__attribute__((objc_root_class))
@interface NSObject <NSObject>
+ (instancetype)alloc;
+ (Class)class;
- (instancetype)init;
- (id)copy;
@end
@interface NSData : NSObject
@end
@interface NSString : NSObject
@property(readonly) const char *UTF8String;
+ (instancetype)stringWithUTF8String:(const char *)text;
+ (instancetype)stringWithFormat:(NSString *)format, ... __attribute__((format(__NSString__, 1, 2)));
- (instancetype)initWithData:(NSData *)data encoding:(NSStringEncoding)encoding;
- (BOOL)isEqualToString:(NSString *)other;
- (NSString *)stringByAppendingString:(NSString *)other;
@end
@interface NSConstantString : NSString
@end
struct NSFastEnumerationState { unsigned long state; id __unsafe_unretained *itemsPtr; unsigned long *mutationsPtr; unsigned long extra[5]; };
@interface NSArray<Kind> : NSObject
+ (instancetype)arrayWithObjects:(const Kind[])objects count:(NSUInteger)count;
@end
@interface NSSet<Kind> : NSObject
- (NSUInteger)countByEnumeratingWithState:(NSFastEnumerationState *)state objects:(id __unsafe_unretained[])buffer count:(NSUInteger)count;
@end
@interface NSDictionary<Key, Kind> : NSObject
- (Kind)objectForKeyedSubscript:(Key)key;
@end
@interface NSURL : NSObject
@property(readonly) NSString *absoluteString;
+ (instancetype)URLWithString:(NSString *)text;
@end
@interface NSError : NSObject
@property(readonly) NSString *domain;
@property(readonly) NSInteger code;
@property(readonly) NSDictionary<NSString *, id> *userInfo;
@end
extern "C" NSString *const NSURLErrorDomain;
extern "C" NSString *const NSUnderlyingErrorKey;

typedef struct dispatch_queue_s *dispatch_queue_t;
extern "C" dispatch_queue_t dispatch_get_main_queue(void);
extern "C" void dispatch_async(dispatch_queue_t queue, void (^block)(void));
