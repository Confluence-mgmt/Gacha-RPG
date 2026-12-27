// Apple's own window that asks where to put a file. Called from HandOver/Phone/AppleWindow.cs. Our own code, Apple's documented calls:
// developer.apple.com/documentation/uikit/uidocumentpickerviewcontroller/init(forexporting:)
//
// It moves the file out of the app instead of copying it: Apple asks not to copy without need, and so nothing is left here.
// Not the share sheet (UIActivityViewController): that one has "Copy", and then the data lies on the clipboard, open to other apps.
//
// Everything here runs on the main thread, as Unity's scripts do. It compiles with and without ARC: Unity decides that, not we.
#import <UIKit/UIKit.h>
#include <string.h>

// The numbers that PhoneAnswers.cs knows.
enum { GameHandOverNone = 0, GameHandOverOpened = 1, GameHandOverKept = 2, GameHandOverCancelled = 3, GameHandOverFailed = 4 };

@interface GameHandOverDelegate : NSObject <UIDocumentPickerDelegate>
@end

static int gameHandOverState = GameHandOverNone;
static UIDocumentPickerViewController *gameHandOverPicker = nil;
static GameHandOverDelegate *gameHandOverDelegate = nil;
static NSTimeInterval gameHandOverGoneSince = 0;

static void GameHandOverEnd(int state)
{
    gameHandOverState = state;
    gameHandOverPicker.delegate = nil;
#if !__has_feature(objc_arc)
    [gameHandOverPicker autorelease];
#endif
    gameHandOverPicker = nil;
}

@implementation GameHandOverDelegate
- (void)documentPicker:(UIDocumentPickerViewController *)controller didPickDocumentsAtURLs:(NSArray<NSURL *> *)urls
{
    if (controller == gameHandOverPicker) GameHandOverEnd([urls count] > 0 ? GameHandOverKept : GameHandOverCancelled);
}

- (void)documentPickerWasCancelled:(UIDocumentPickerViewController *)controller
{
    if (controller == gameHandOverPicker) GameHandOverEnd(GameHandOverCancelled);
}
@end

static UIViewController *GameHandOverFront(void)
{
    UIViewController *front = nil;
    for (UIScene *scene in [UIApplication sharedApplication].connectedScenes) {
        if (![scene isKindOfClass:[UIWindowScene class]]) continue;
        UIWindow *window = ((UIWindowScene *)scene).keyWindow;
        if (window.rootViewController == nil) continue;
        front = window.rootViewController;
        if (scene.activationState == UISceneActivationStateForegroundActive) break;
    }
    while (front.presentedViewController != nil && !front.presentedViewController.isBeingDismissed) front = front.presentedViewController;
    return front;
}

extern "C" {

// Library/Caches: only this app can read it, and Apple puts nothing of it into a backup. Not Documents, which can be shared and is backed up.
// Unity frees what it gets here.
const char *GameHandOverFolder(void)
{
    @autoreleasepool {
        NSString *caches = [NSSearchPathForDirectoriesInDomains(NSCachesDirectory, NSUserDomainMask, YES) firstObject];
        return strdup([[caches stringByAppendingPathComponent:@"export"] fileSystemRepresentation]);
    }
}

void GameHandOverOpen(const char *file)
{
    @autoreleasepool {
        UIViewController *front = GameHandOverFront();
        if (front == nil) {
            gameHandOverState = GameHandOverFailed;
            return;
        }
        if (gameHandOverDelegate == nil) gameHandOverDelegate = [[GameHandOverDelegate alloc] init];
        NSURL *url = [NSURL fileURLWithPath:[[NSFileManager defaultManager] stringWithFileSystemRepresentation:file length:strlen(file)]];
        gameHandOverPicker = [[UIDocumentPickerViewController alloc] initForExportingURLs:@[ url ]];
        gameHandOverPicker.delegate = gameHandOverDelegate;
        gameHandOverGoneSince = 0;
        gameHandOverState = GameHandOverOpened;
        [front presentViewController:gameHandOverPicker animated:YES completion:nil];
    }
}

int GameHandOverState(void)
{
    // The window is gone and nobody said why: the game would wait for ever. An answer may come a moment after the window went.
    if (gameHandOverState == GameHandOverOpened) {
        NSTimeInterval now = [NSProcessInfo processInfo].systemUptime;
        if (gameHandOverPicker.presentingViewController != nil) gameHandOverGoneSince = 0;
        else if (gameHandOverGoneSince == 0) gameHandOverGoneSince = now;
        else if (now - gameHandOverGoneSince > 2) GameHandOverEnd(GameHandOverCancelled);
    }
    return gameHandOverState;
}

void GameHandOverClose(void)
{
    if (gameHandOverState != GameHandOverOpened) return;
    UIViewController *over = gameHandOverPicker.presentingViewController;
    GameHandOverEnd(GameHandOverCancelled);
    [over dismissViewControllerAnimated:NO completion:nil];
}

}
