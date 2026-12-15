import 'dart:convert';

import 'package:http/http.dart' as http;
import 'api_errors.dart';

enum LoginFailure {
  /// 401: the email or the password is wrong.
  wrongCredentials,

  /// No connection, a timeout, or any answer other than 200 / 401.
  /// Example: nginx answers 502 while the backend is stopped.
  unavailable,
}

class LoginException implements Exception {
  final LoginFailure failure;
  const LoginException(this.failure);
}

class LoginResult {
  final String token;
  final DateTime expiresAt;
  const LoginResult(this.token, this.expiresAt);
}

enum SignupFailure {
  /// 400: a field is wrong, see [SignupException.fieldErrors].
  invalid,

  /// 503: the backend could not send the email. Nothing was saved.
  emailNotSent,

  /// No connection, a timeout, or any other answer.
  unavailable,
}

class SignupException implements Exception {
  final SignupFailure failure;

  /// For [SignupFailure.invalid]: the backend's messages, keys in lower case.
  final Map<String, List<String>> fieldErrors;
  const SignupException(this.failure, {this.fieldErrors = const {}});
}

enum VerifyFailure {
  /// 400 with triesLeft > 0.
  wrongCode,

  /// 400 with triesLeft 0: the backend deleted the sign-up.
  noTriesLeft,

  /// 400 without triesLeft: the username or email was taken meanwhile.
  invalid,

  /// 410: the code is older than 10 minutes.
  expired,

  /// 404: there is no pending sign-up for this email.
  noPendingSignup,

  /// No connection, a timeout, or any other answer.
  unavailable,
}

class VerifyException implements Exception {
  final VerifyFailure failure;
  final int triesLeft;
  final Map<String, List<String>> fieldErrors;
  const VerifyException(
    this.failure, {
    this.triesLeft = 0,
    this.fieldErrors = const {},
  });
}

enum PasswordResetFailure {
  /// 404 on the first step: no account has this email.
  notRegistered,

  /// 503 on the first step: the email could not be sent.
  emailNotSent,

  /// 400 with field errors (a bad email, a bad new password).
  invalid,

  /// 400 with "triesLeft" above 0: the code is wrong, the person can try again.
  wrongCode,

  /// The code cannot be used any more: expired, already used, no tries left,
  /// or there is no request for this email.
  codeUnusable,

  /// No connection, a timeout, or an answer nobody expected.
  unavailable,
}

class PasswordResetException implements Exception {
  final PasswordResetFailure failure;

  /// The backend's own sentence, when it sent one ("... has expired").
  final String? message;
  final Map<String, List<String>> fieldErrors;
  final int? triesLeft;
  const PasswordResetException(
    this.failure, {
    this.message,
    this.fieldErrors = const {},
    this.triesLeft,
  });
}

class AuthRepository {
  final String baseUrl;
  final http.Client _client;

  AuthRepository({required this.baseUrl, http.Client? client})
    : _client = client ?? http.Client();

  static const _timeout = Duration(seconds: 10);
  static const _resetRequestPath = '/auth/password-reset';
  static const _resetConfirmPath = '/auth/password-reset/confirm';
  
  /// POST /auth/login. The backend field is called "username", but it accepts
  /// an email as well (it looks for an "@"), so the email goes in there.
  Future<LoginResult> login({
    required String email,
    required String password,
  }) async {
    final http.Response response;
    try {
      response = await _client
          .post(
            Uri.parse('$baseUrl/auth/login'),
            headers: {
              'Accept': 'application/json',
              'Content-Type': 'application/json',
            },
            body: jsonEncode({'username': email, 'password': password}),
          )
          .timeout(_timeout);
    } catch (_) {
      throw const LoginException(LoginFailure.unavailable);
    }

    if (response.statusCode == 401) {
      throw const LoginException(LoginFailure.wrongCredentials);
    }
    if (response.statusCode != 200) {
      throw const LoginException(LoginFailure.unavailable);
    }

    try {
      final json = jsonDecode(response.body) as Map<String, dynamic>;
      return LoginResult(
        json['token'] as String,
        _parseUtc(json['expiresAt'] as String),
      );
    } catch (_) {
      throw const LoginException(LoginFailure.unavailable);
    }
  }

  /// POST /auth/signup. The backend emails a 6-digit code and keeps the sign-up
  /// pending for 10 minutes. Calling it again with the same values sends a new code
  /// (there is no resend endpoint).
  Future<void> signup({
    required String email,
    required String username,
    required String password,
  }) async {
    final http.Response response;
    try {
      response = await _client
          .post(
            Uri.parse('$baseUrl/auth/signup'),
            headers: const {
              'Accept': 'application/json',
              'Content-Type': 'application/json',
            },
            body: jsonEncode({
              'email': email,
              'username': username,
              'password': password,
            }),
          )
          .timeout(_timeout);
    } catch (_) {
      throw const SignupException(SignupFailure.unavailable);
    }

    switch (response.statusCode) {
      case 202:
        return;
      case 400:
        throw SignupException(
          SignupFailure.invalid,
          fieldErrors: parseFieldErrors(response.body),
        );
      case 503:
        throw const SignupException(SignupFailure.emailNotSent);
      default:
        throw const SignupException(SignupFailure.unavailable);
    }
  }

  /// POST /auth/verify. Completes normally when the account was created (201).
  Future<void> verify({required String email, required String code}) async {
    final http.Response response;
    try {
      response = await _client
          .post(
            Uri.parse('$baseUrl/auth/verify'),
            headers: const {
              'Accept': 'application/json',
              'Content-Type': 'application/json',
            },
            body: jsonEncode({'email': email, 'code': code}),
          )
          .timeout(_timeout);
    } catch (_) {
      throw const VerifyException(VerifyFailure.unavailable);
    }

    switch (response.statusCode) {
      case 201:
        return;
      case 400:
        final left = _triesLeft(response.body);
        if (left != null) {
          throw VerifyException(
            left > 0 ? VerifyFailure.wrongCode : VerifyFailure.noTriesLeft,
            triesLeft: left,
          );
        }
        throw VerifyException(
          VerifyFailure.invalid,
          fieldErrors: parseFieldErrors(response.body),
        );
      case 404:
        throw const VerifyException(VerifyFailure.noPendingSignup);
      case 410:
        throw const VerifyException(VerifyFailure.expired);
      default:
        throw const VerifyException(VerifyFailure.unavailable);
    }
  }

  /// A wrong code answers 400 with an extra "triesLeft" number.
  static int? _triesLeft(String body) {
    try {
      final json = jsonDecode(body);
      final value = json is Map ? json['triesLeft'] : null;
      return value is int ? value : null;
    } catch (_) {
      return null;
    }
  }

  /// Step 1: sends a 6-digit code to the email.
  Future<void> requestPasswordReset(String email) async {
    final response = await _postReset(_resetRequestPath, {'email': email});
    if (response.statusCode >= 200 && response.statusCode < 300) return;
    throw _resetFailure(response, firstStep: true);
  }

  /// Step 2 (no [newPassword]): only checks the code. A wrong code costs one of
  /// the 5 tries. Step 3 (with [newPassword]): checks it again and saves the
  /// password; the code can be used once.
  Future<void> confirmPasswordReset({
    required String email,
    required String code,
    String? newPassword,
  }) async {
    final response = await _postReset(_resetConfirmPath, {
      'email': email,
      'code': code,
      if (newPassword != null) 'newPassword': newPassword,
    });
    if (response.statusCode >= 200 && response.statusCode < 300) return;
    throw _resetFailure(response, firstStep: false);
  }

  Future<http.Response> _postReset(String path, Map<String, dynamic> body) async {
    try {
      return await _client
          .post(
            Uri.parse('$baseUrl$path'),
            headers: {
              'Accept': 'application/json',
              'Content-Type': 'application/json',
            },
            body: jsonEncode(body),
          )
          .timeout(_timeout);
    } catch (_) {
      throw const PasswordResetException(PasswordResetFailure.unavailable);
    }
  }

  PasswordResetException _resetFailure(http.Response response, {required bool firstStep}) {
    final status = response.statusCode;
    final title = parseTitle(response.body);

    if (status == 400) {
      final fields = parseFieldErrors(response.body);
      final tries = _triesLeft(response.body);
      if (tries != null) {
        // A wrong code. With no tries left the code is dead.
        return PasswordResetException(
          tries > 0 ? PasswordResetFailure.wrongCode : PasswordResetFailure.codeUnusable,
          message: fields['code']?.firstOrNull,
          triesLeft: tries,
        );
      }
      return PasswordResetException(PasswordResetFailure.invalid, fieldErrors: fields);
    }
    if (firstStep) {
      if (status == 404) {
        return PasswordResetException(PasswordResetFailure.notRegistered, message: title);
      }
      if (status == 503) {
        return PasswordResetException(PasswordResetFailure.emailNotSent, message: title);
      }
    } else if (status == 404 || status == 409 || status == 410) {
      return PasswordResetException(PasswordResetFailure.codeUnusable, message: title);
    }
    return const PasswordResetException(PasswordResetFailure.unavailable);
  }

  /// POST /auth/logout with the token that is being given up. Best effort: the
  /// caller has already signed out locally, so no connection, or a token the
  /// backend no longer knows, changes nothing for the user.
  Future<void> logout(String token) async {
    try {
      await _client
          .post(
            Uri.parse('$baseUrl/auth/logout'),
            headers: {
              'Accept': 'application/json',
              'Authorization': 'Bearer $token',
            },
          )
          .timeout(_timeout);
    } catch (_) {
      // Ignored on purpose, see above.
    }
  }

  /// The backend sends UTC. If the "Z" is missing, it is still read as UTC.
  static DateTime _parseUtc(String value) {
    final hasZone =
        value.endsWith('Z') || RegExp(r'[+-]\d\d:\d\d$').hasMatch(value);
    return DateTime.parse(hasZone ? value : '${value}Z').toUtc();
  }
}
