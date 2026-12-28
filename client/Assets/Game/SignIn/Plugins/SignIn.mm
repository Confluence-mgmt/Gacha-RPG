// Apple's two windows for signing in. Called from SignIn/Phone/AppleSignIn.cs. Our own code, Apple's documented calls:
// developer.apple.com/documentation/authenticationservices/asauthorizationcontroller (Sign in with Apple)
// developer.apple.com/documentation/authenticationservices/aswebauthenticationsession (a web page: Google, see README.md)
//
// We ask for no name and no email: requestedScopes stays empty. Nothing is logged. The words are in SignIn/Logic/PhoneAnswers.cs.
// Everything here runs on the main thread, as Unity's scripts do. It compiles with and without ARC: Unity decides that, not we.
#import <AuthenticationServices/AuthenticationServices.h>
#import <UIKit/UIKit.h>
#include <string.h>

#if __has_feature(objc_arc)
#define GAME_SIGN_IN_FREE(thing) (thing) = nil
#else
#define GAME_SIGN_IN_FREE(thing) do { [(thing) autorelease]; (thing) = nil; } while (0)
#endif

static UIWindow *GameSignInWindow(void)
{
    UIWindow *any = nil;
    for (UIScene *scene in [UIApplication sharedApplication].connectedScenes) {
        if (![scene isKindOfClass:[UIWindowScene class]]) continue;
        UIWindow *window = ((UIWindowScene *)scene).keyWindow;
        if (window == nil) continue;
        any = window;
        if (scene.activationState == UISceneActivationStateForegroundActive) break;
    }
    return any;
}

// True when a fault of the network lies anywhere underneath.
static BOOL GameSignInIsNetwork(NSError *error)
{
    for (int deep = 0; error != nil && deep < 8; deep++, error = error.userInfo[NSUnderlyingErrorKey])
        if ([error.domain isEqualToString:NSURLErrorDomain]) return YES;
    return NO;
}

// What each window said last. Kept with copy, freed by the next one.
static NSString *gameSignInState = nil;
static NSString *gameSignInWebState = nil;

static void GameSignInSay(NSString *__strong *place, NSString *text)
{
#if !__has_feature(objc_arc)
    [*place autorelease];
#endif
    *place = [text copy];
}

@interface GameSignInDelegate : NSObject <ASAuthorizationControllerDelegate, ASAuthorizationControllerPresentationContextProviding, ASWebAuthenticationPresentationContextProviding>
@end

static GameSignInDelegate *gameSignInDelegate = nil;
static ASAuthorizationController *gameSignInController = nil;
static ASWebAuthenticationSession *gameSignInSession = nil;
static int gameSignInWebNumber = 0;

@implementation GameSignInDelegate
- (ASPresentationAnchor)presentationAnchorForAuthorizationController:(ASAuthorizationController *)controller
{
    return GameSignInWindow();
}

- (ASPresentationAnchor)presentationAnchorForWebAuthenticationSession:(ASWebAuthenticationSession *)session
{
    return GameSignInWindow();
}

- (void)authorizationController:(ASAuthorizationController *)controller didCompleteWithAuthorization:(ASAuthorization *)authorization
{
    if (controller != gameSignInController) return;
    NSString *said = @"failed:not from Apple";
    if ([authorization.credential isKindOfClass:[ASAuthorizationAppleIDCredential class]]) {
        ASAuthorizationAppleIDCredential *credential = (ASAuthorizationAppleIDCredential *)authorization.credential;
        NSString *token = nil;
        NSString *code = nil;
        if (credential.identityToken != nil) token = [[NSString alloc] initWithData:credential.identityToken encoding:NSUTF8StringEncoding];
        if (credential.authorizationCode != nil) code = [[NSString alloc] initWithData:credential.authorizationCode encoding:NSUTF8StringEncoding];
        said = token == nil ? @"failed:no token" : [NSString stringWithFormat:@"token:%@ %@", token, code == nil ? @"" : code];
#if !__has_feature(objc_arc)
        [token release];
        [code release];
#endif
    }
    GameSignInSay(&gameSignInState, said);
}

- (void)authorizationController:(ASAuthorizationController *)controller didCompleteWithError:(NSError *)error
{
    if (controller != gameSignInController) return;
    if (GameSignInIsNetwork(error)) GameSignInSay(&gameSignInState, @"no-network");
    else if ([error.domain isEqualToString:ASAuthorizationErrorDomain] && error.code == ASAuthorizationErrorCanceled) GameSignInSay(&gameSignInState, @"cancelled");
    else GameSignInSay(&gameSignInState, [NSString stringWithFormat:@"failed:apple %ld", (long)error.code]);
}
@end

extern "C" {

void GameSignInClose(void)
{
    ASAuthorizationController *gone = gameSignInController;
    GameSignInSay(&gameSignInState, @"");
    if (gone == nil) return;
    gone.delegate = nil;
    if (@available(iOS 16.0, *)) [gone cancel];
    GAME_SIGN_IN_FREE(gameSignInController);
}

void GameSignInApple(const char *nonce)
{
    @autoreleasepool {
        GameSignInClose();
        if (GameSignInWindow() == nil) {
            GameSignInSay(&gameSignInState, @"failed:no window");
            return;
        }
        if (gameSignInDelegate == nil) gameSignInDelegate = [[GameSignInDelegate alloc] init];
        ASAuthorizationAppleIDProvider *provider = [[ASAuthorizationAppleIDProvider alloc] init];
        ASAuthorizationAppleIDRequest *request = [provider createRequest];
        request.requestedScopes = @[];
        request.nonce = [NSString stringWithUTF8String:nonce];
        gameSignInController = [[ASAuthorizationController alloc] initWithAuthorizationRequests:@[ request ]];
#if !__has_feature(objc_arc)
        [provider release];
#endif
        gameSignInController.delegate = gameSignInDelegate;
        gameSignInController.presentationContextProvider = gameSignInDelegate;
        GameSignInSay(&gameSignInState, @"open");
        [gameSignInController performRequests];
    }
}

// Unity frees what it gets here.
const char *GameSignInState(void)
{
    @autoreleasepool {
        return strdup(gameSignInState == nil ? "" : [gameSignInState UTF8String]);
    }
}

void GameSignInWebClose(void)
{
    gameSignInWebNumber++; // what still comes from it is of no matter
    GameSignInSay(&gameSignInWebState, @"");
    if (gameSignInSession == nil) return;
    [gameSignInSession cancel];
    GAME_SIGN_IN_FREE(gameSignInSession);
}

void GameSignInWeb(const char *address, const char *scheme)
{
    @autoreleasepool {
        GameSignInWebClose();
        int mine = gameSignInWebNumber;
        NSURL *url = [NSURL URLWithString:[NSString stringWithUTF8String:address]];
        if (url == nil || GameSignInWindow() == nil) {
            GameSignInSay(&gameSignInWebState, @"failed:no window");
            return;
        }
        if (gameSignInDelegate == nil) gameSignInDelegate = [[GameSignInDelegate alloc] init];
        GameSignInSay(&gameSignInWebState, @"open");
        // The older call with a scheme: the one with a Callback needs iOS 17.4, and we have to run on 16.
        gameSignInSession = [[ASWebAuthenticationSession alloc] initWithURL:url callbackURLScheme:[NSString stringWithUTF8String:scheme] completionHandler:^(NSURL *back, NSError *error) {
            dispatch_async(dispatch_get_main_queue(), ^{
                if (mine != gameSignInWebNumber) return;
                if (back != nil) GameSignInSay(&gameSignInWebState, [@"back:" stringByAppendingString:back.absoluteString]);
                else if (GameSignInIsNetwork(error)) GameSignInSay(&gameSignInWebState, @"no-network");
                else if ([error.domain isEqualToString:ASWebAuthenticationSessionErrorDomain] && error.code == ASWebAuthenticationSessionErrorCodeCanceledLogin) GameSignInSay(&gameSignInWebState, @"cancelled");
                else GameSignInSay(&gameSignInWebState, [NSString stringWithFormat:@"failed:web %ld", (long)error.code]);
            });
        }];
        gameSignInSession.presentationContextProvider = gameSignInDelegate;
        if (![gameSignInSession start]) GameSignInSay(&gameSignInWebState, @"failed:not started");
    }
}

const char *GameSignInWebState(void)
{
    @autoreleasepool {
        return strdup(gameSignInWebState == nil ? "" : [gameSignInWebState UTF8String]);
    }
}

}
