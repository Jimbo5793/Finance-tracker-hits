import 'package:flutter/material.dart';

import '../screens/session_expired_dialog.dart';
import 'auth_session.dart';

/// What happens when the backend answers 401 to a request that carried a token.
/// The person stays on the page they were on, sees the "session timed out"
/// dialog, and only after OK is signed out (the router then opens /login).
class SessionExpiry {
  final AuthSession session;
  final GlobalKey<NavigatorState> navigatorKey;

  SessionExpiry({required this.session, required this.navigatorKey});

  bool _showing = false;

  /// Pass this to AuthorizedClient as `onUnauthorized`.
  void onUnauthorized() {
    // Several requests can fail at once: one dialog is enough. Nothing to do
    // either when the person is already signed out (e.g. pressed Log out).
    if (_showing || !session.isLoggedIn) return;
    _showing = true;

    WidgetsBinding.instance.addPostFrameCallback((_) async {
      final context = navigatorKey.currentContext;
      try {
        if (context != null && context.mounted) {
          await showSessionExpiredDialog(context);
        }
      } finally {
        // Close the form dialogs still open under it, otherwise they would
        // stay on top of the login page.
        navigatorKey.currentState?.popUntil((r) => r is! PopupRoute);
        _showing = false;
        await session.signOut();
      }
    });
  }
}
