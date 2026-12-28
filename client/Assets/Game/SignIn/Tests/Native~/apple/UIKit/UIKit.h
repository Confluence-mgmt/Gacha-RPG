// Declarations of ours after Apple's pages, just what SignIn.mm uses, so that clang can read it without a Mac. Never in a build.
#pragma once
#import <Foundation/Foundation.h>
typedef enum : NSInteger { UISceneActivationStateForegroundActive = 0 } UISceneActivationState;
@interface UIWindow : NSObject
@end
@interface UIScene : NSObject
@property(readonly) UISceneActivationState activationState;
@end
@interface UIWindowScene : UIScene
@property(readonly) UIWindow *keyWindow;
@end
@interface UIApplication : NSObject
@property(class, readonly) UIApplication *sharedApplication;
@property(readonly) NSSet<UIScene *> *connectedScenes;
@end
