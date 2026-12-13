import 'dart:convert';

import 'package:http/http.dart' as http;

import '../models/conversion_preview.dart';

/// Something went wrong talking to the settings endpoints. [statusCode] is null
/// for no connection / timeout.
class SettingsException implements Exception {
  final int? statusCode;
  const SettingsException([this.statusCode]);
}

class UserProfile {
  final String username;
  final String email;
  const UserProfile({required this.username, required this.email});

  factory UserProfile.fromJson(Map<String, dynamic> json) => UserProfile(
    username: json['username'] as String,
    email: json['email'] as String,
  );
}

class SettingsRepository {
  final String baseUrl;
  final Future<String?> Function() tokenProvider;
  final http.Client _client;

  SettingsRepository({
    required this.baseUrl,
    required this.tokenProvider,
    http.Client? client,
  }) : _client = client ?? http.Client();

  static const _timeout = Duration(seconds: 10);

  Future<Map<String, String>> _headers({bool json = false}) async {
    final token = await tokenProvider();
    return {
      'Accept': 'application/json',
      if (json) 'Content-Type': 'application/json',
      if (token != null) 'Authorization': 'Bearer $token',
    };
  }

  Future<http.Response> _run(Future<http.Response> Function() request) async {
    try {
      return await request().timeout(_timeout);
    } catch (_) {
      throw const SettingsException();
    }
  }

  /// GET /users/me/primary-currency. Null until the user has chosen one.
  Future<String?> getPrimaryCurrency() async {
    final response = await _run(
      () async => _client.get(
        Uri.parse('$baseUrl/users/me/primary-currency'),
        headers: await _headers(),
      ),
    );
    if (response.statusCode != 200) {
      throw SettingsException(response.statusCode);
    }
    try {
      final json = jsonDecode(response.body) as Map<String, dynamic>;
      return json['primaryCurrency'] as String?;
    } catch (_) {
      throw SettingsException(response.statusCode);
    }
  }

  /// PUT /users/me/primary-currency. Returns the saved code.
  Future<String> setPrimaryCurrency(String code) async {
    final response = await _run(
      () async => _client.put(
        Uri.parse('$baseUrl/users/me/primary-currency'),
        headers: await _headers(json: true),
        body: jsonEncode({'primaryCurrency': code}),
      ),
    );
    if (response.statusCode != 200) {
      throw SettingsException(response.statusCode);
    }
    try {
      final json = jsonDecode(response.body) as Map<String, dynamic>;
      return (json['primaryCurrency'] as String?) ?? code;
    } catch (_) {
      return code;
    }
  }

  /// GET /exchange-rates/convert for 1 [from]. Null when the backend has no
  /// rate for the pair (it answers 400). Throws on anything else.
  Future<ConversionPreview?> getRate(
    String from,
    String to, {
    double amount = 1,
  }) async {
    final response = await _run(
      () async => _client.get(
        Uri.parse(
          '$baseUrl/exchange-rates/convert?from=$from&to=$to'
          '&amount=${amount.toStringAsFixed(2)}',
        ),
        headers: await _headers(),
      ),
    );
    if (response.statusCode == 400 || response.statusCode == 409) return null;
    if (response.statusCode != 200) {
      throw SettingsException(response.statusCode);
    }
    try {
      return ConversionPreview.fromJson(
        jsonDecode(response.body) as Map<String, dynamic>,
      );
    } catch (_) {
      throw SettingsException(response.statusCode);
    }
  }

  /// GET /plans/current: does the user have a plan this month? Any failure
  /// counts as "no", the dialog then just leaves the plan line out.
  Future<bool> hasCurrentPlan() async {
    try {
      final response = await _run(
        () async => _client.get(
          Uri.parse('$baseUrl/plans/current'),
          headers: await _headers(),
        ),
      );
      if (response.statusCode != 200) return false;
      final json = jsonDecode(response.body) as Map<String, dynamic>;
      return json['hasPlan'] == true;
    } catch (_) {
      return false;
    }
  }

  /// GET /users/me ({ "username", "email" }). Null while the backend has no
  /// such endpoint, or on any failure: the Account card is then left out.
  Future<UserProfile?> getProfile() async {
    try {
      final response = await _run(
        () async => _client.get(
          Uri.parse('$baseUrl/users/me'),
          headers: await _headers(),
        ),
      );
      if (response.statusCode != 200) return null;
      return UserProfile.fromJson(
        jsonDecode(response.body) as Map<String, dynamic>,
      );
    } catch (_) {
      return null;
    }
  }
}
