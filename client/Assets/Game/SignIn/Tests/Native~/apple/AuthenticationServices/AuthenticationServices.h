// Declarations of ours after Apple's pages, just what SignIn.mm uses, so that clang can read it without a Mac. Never in a build.
#pragma once
#import <UIKit/UIKit.h>
typedef UIWindow *ASPresentationAnchor;
typedef NSString *ASAuthorizationScope;
enum : NSInteger { ASAuthorizationErrorCanceled = 1001 };
extern "C" NSString *const ASAuthorizationErrorDomain;
enum : NSInteger { ASWebAuthenticationSessionErrorCodeCanceledLogin = 1 };
extern "C" NSString *const ASWebAuthenticationSessionErrorDomain;

@protocol ASAuthorizationCredential <NSObject>
@end
@interface ASAuthorization : NSObject
@property(readonly) id<ASAuthorizationCredential> credential;
@end
@interface ASAuthorizationAppleIDCredential : NSObject <ASAuthorizationCredential>
@property(readonly) NSData *identityToken;
@property(readonly) NSData *authorizationCode;
@end
@interface ASAuthorizationRequest : NSObject
@end
@interface ASAuthorizationAppleIDRequest : ASAuthorizationRequest
@property(copy) NSArray<ASAuthorizationScope> *requestedScopes;
@property(copy) NSString *nonce;
@end
@interface ASAuthorizationAppleIDProvider : NSObject
- (ASAuthorizationAppleIDRequest *)createRequest;
@end

@class ASAuthorizationController;
@protocol ASAuthorizationControllerDelegate <NSObject>
@optional
- (void)authorizationController:(ASAuthorizationController *)controller didCompleteWithAuthorization:(ASAuthorization *)authorization;
- (void)authorizationController:(ASAuthorizationController *)controller didCompleteWithError:(NSError *)error;
@end
@protocol ASAuthorizationControllerPresentationContextProviding <NSObject>
@required
- (ASPresentationAnchor)presentationAnchorForAuthorizationController:(ASAuthorizationController *)controller;
@end
@interface ASAuthorizationController : NSObject
@property(weak) id<ASAuthorizationControllerDelegate> delegate;
@property(weak) id<ASAuthorizationControllerPresentationContextProviding> presentationContextProvider;
- (instancetype)initWithAuthorizationRequests:(NSArray<ASAuthorizationRequest *> *)requests;
- (void)performRequests;
- (void)cancel __attribute__((availability(ios, introduced=16.0)));
@end

@class ASWebAuthenticationSession;
@protocol ASWebAuthenticationPresentationContextProviding <NSObject>
@required
- (ASPresentationAnchor)presentationAnchorForWebAuthenticationSession:(ASWebAuthenticationSession *)session;
@end
@interface ASWebAuthenticationSession : NSObject
@property(weak) id<ASWebAuthenticationPresentationContextProviding> presentationContextProvider;
- (instancetype)initWithURL:(NSURL *)url callbackURLScheme:(NSString *)scheme completionHandler:(void (^)(NSURL *back, NSError *error))handler;
- (BOOL)start;
- (void)cancel;
@end
