# 0116: How does an account open with a login at Apple or Google?

**Status:** proposed (T-116; its reviewer and the orchestrator accept it)

## The question

A guest account lives in the secret of one phone. Linking must bring it back on a new one, without becoming the easiest way to steal it. T-117 to T-120 build on what is decided here.

## Options

| | A: check the token ourselves | B: an account service (Unity, Firebase) | C: trade Apple's and Google's code on our server |
|---|---|---|---|
| What it is | The phone brings the signed identity token, we check it with the open keys | Another company keeps the logins | The phone brings a code, our server asks the maker with a secret of ours |
| What can go wrong | A rule of the check is forgotten | Their outage is ours, a new contract, more data of players elsewhere | Our secrets for both makers must be on every server; each login waits for them |
| Cost to build and keep | One library of Microsoft, two addresses for keys | A package in the app, a bill that grows | Client secrets that run out (Apple: six months) |

## The choice

**A.** It is what both makers describe for a backend, needs no secret of ours at all, and works while the makers are down for as long as their keys are known. C comes only for deleting (T-118), where Apple wants it.

What goes with it:

1. **The one-time number is a row, not a signed text.** "Once" must hold on all servers together. It is used up in a transaction before the change, bound to the player or new phone, the provider and the one request.
2. **The provider sees only a hash of the number**, for both the same way.
3. **A second link and unlinking need a sign-in with a login that is linked.** It does not prove that the owner was asked: a thief with an open phone may be able to open the window of Apple or Google too. For that there is a way back for some days (ruling R81, T-150). The standard answer for changing the ways into an account (OWASP Authentication Cheat Sheet, "Require Re-authentication for Sensitive Features"). Cost: one more window when somebody links both.
4. **Signing out the others takes their secret.** A phone that is signed out becomes a new guest with its next login. An old app sees no new error code.
5. **Keys from anywhere but the maker need `Development`.** No setting of ours can turn it on.
6. **News for the other phones wait in a table** until the app looks. There is no push in the project.

## What would change it

- Real tokens that differ from the pages (T-124 is the first time one is seen).
- Many players who lost their only login and ask support to take a link away. Then a way with a wait of some days and news on all phones would be better than a proof.
