// The device secret in the iOS Keychain. Called from Net/Phone/KeychainSecretStore.cs. Our own code, Apple's documented calls:
// developer.apple.com/documentation/security/storing-keys-in-the-keychain
//
// WhenUnlockedThisDeviceOnly: readable only while the phone is unlocked, and it never leaves this phone, not in a backup either.
// iOS keeps the item when the app is deleted, so a player who installs the game again has the account back.
//
// It compiles with and without ARC: Unity decides that, not we.
#import <Foundation/Foundation.h>
#import <Security/Security.h>
#include <string.h>

static NSDictionary *GameDeviceSecretItem(void)
{
    NSString *app = [[NSBundle mainBundle] bundleIdentifier];
    return @{
        (__bridge id)kSecClass : (__bridge id)kSecClassGenericPassword,
        (__bridge id)kSecAttrService : [(app != nil ? app : @"game") stringByAppendingString:@".device-secret"],
        (__bridge id)kSecAttrAccount : @"device",
    };
}

extern "C" {

// The status of the Keychain, 0 when it went well. A secret longer than the room for it gives its true length and no bytes.
int GameDeviceSecretRead(unsigned char *bytes, int room, int *length)
{
    *length = 0;
    @autoreleasepool {
        NSMutableDictionary *query = [NSMutableDictionary dictionaryWithDictionary:GameDeviceSecretItem()];
        query[(__bridge id)kSecReturnData] = @YES;
        query[(__bridge id)kSecMatchLimit] = (__bridge id)kSecMatchLimitOne;
        CFTypeRef found = NULL;
        OSStatus status = SecItemCopyMatching((__bridge CFDictionaryRef)query, &found);
        if (status != errSecSuccess) return (int)status;
        NSData *data = (NSData *)CFBridgingRelease(found);
        *length = (int)[data length];
        if (*length <= room) memcpy(bytes, [data bytes], (size_t)*length);
        return 0;
    }
}

// Without replace an item that is there already stays, and the answer is errSecDuplicateItem. With it the Keychain changes the item in one step: it is never
// deleted, so wherever the app ends the old secret or the new one is there.
// developer.apple.com/documentation/security/updating-and-deleting-keychain-items
int GameDeviceSecretSave(const unsigned char *bytes, int length, int replace)
{
    @autoreleasepool {
        NSData *secret = [NSData dataWithBytes:bytes length:(NSUInteger)length];
        if (replace) {
            NSDictionary *change = @{ (__bridge id)kSecValueData : secret };
            OSStatus changed = SecItemUpdate((__bridge CFDictionaryRef)GameDeviceSecretItem(), (__bridge CFDictionaryRef)change);
            if (changed != errSecItemNotFound) return (int)changed;
        }
        NSMutableDictionary *item = [NSMutableDictionary dictionaryWithDictionary:GameDeviceSecretItem()];
        item[(__bridge id)kSecValueData] = secret;
        item[(__bridge id)kSecAttrAccessible] = (__bridge id)kSecAttrAccessibleWhenUnlockedThisDeviceOnly;
        return (int)SecItemAdd((__bridge CFDictionaryRef)item, NULL);
    }
}

// An item that cannot be read gets another account name, and with it stays in the Keychain. 0 also when there was none.
int GameDeviceSecretSetAside(void)
{
    @autoreleasepool {
        NSString *name = [NSString stringWithFormat:@"unreadable-%lld", (long long)([[NSDate date] timeIntervalSince1970] * 1000)];
        NSDictionary *change = @{ (__bridge id)kSecAttrAccount : name };
        OSStatus status = SecItemUpdate((__bridge CFDictionaryRef)GameDeviceSecretItem(), (__bridge CFDictionaryRef)change);
        return status == errSecItemNotFound ? 0 : (int)status;
    }
}

}
