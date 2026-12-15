import 'dart:convert';

import 'package:http/http.dart' as http;

import '../models/rate_history.dart';

class RateHistoryException implements Exception {
  final int? statusCode;
  const RateHistoryException([this.statusCode]);
}

/// The exchange rate history (US58). Same shape as the other repositories:
/// copy the constructor and the token header from statistics_repository.dart
/// if yours differs.
class RateHistoryRepository {
  final String baseUrl;
  final Future<String?> Function() tokenProvider;
  final http.Client _client;

  static const _timeout = Duration(seconds: 10);

  RateHistoryRepository({
    required this.baseUrl,
    required this.tokenProvider,
    http.Client? client,
  }) : _client = client ?? http.Client();

  /// GET /exchange-rates/history. One rate per day in [start]..[end] (at most
  /// 366 days), days without a rate are not listed.
  Future<List<DailyRate>> getHistory({
    required String from,
    required String to,
    required DateTime start,
    required DateTime end,
  }) async {
    final body = await _get(
      '/exchange-rates/history'
      '?from=${Uri.encodeQueryComponent(from)}'
      '&to=${Uri.encodeQueryComponent(to)}'
      '&start=${_date(start)}&end=${_date(end)}',
    );
    try {
      final json = jsonDecode(body);
      final rates = json is Map ? json['rates'] : null;
      if (rates is! List) throw const RateHistoryException();
      return [
        for (final r in rates) DailyRate.fromJson(r as Map<String, dynamic>),
      ];
    } on RateHistoryException {
      rethrow;
    } catch (_) {
      throw const RateHistoryException();
    }
  }

  /// PROPOSED endpoint, see [CurrencyChange]. Throws while the backend has none.
  Future<List<CurrencyChange>> getCurrencyChanges() async {
    final body = await _get('/users/me/primary-currency/history');
    try {
      final json = jsonDecode(body);
      if (json is! List) throw const RateHistoryException();
      return [
        for (final c in json) CurrencyChange.fromJson(c as Map<String, dynamic>),
      ];
    } on RateHistoryException {
      rethrow;
    } catch (_) {
      throw const RateHistoryException();
    }
  }

  Future<String> _get(String path) async {
    final token = await tokenProvider();
    final http.Response response;
    try {
      response = await _client
          .get(
            Uri.parse('$baseUrl$path'),
            headers: {
              'Accept': 'application/json',
              if (token != null) 'Authorization': 'Bearer $token',
            },
          )
          .timeout(_timeout);
    } catch (_) {
      throw const RateHistoryException();
    }
    if (response.statusCode != 200) {
      throw RateHistoryException(response.statusCode);
    }
    return response.body;
  }

  static String _date(DateTime d) =>
      '${d.year.toString().padLeft(4, '0')}-'
      '${d.month.toString().padLeft(2, '0')}-'
      '${d.day.toString().padLeft(2, '0')}';
}
