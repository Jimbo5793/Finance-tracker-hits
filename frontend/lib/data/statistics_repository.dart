import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;

import '../models/statistics.dart';

/// A statistics request failed. [message] is the backend's own text for a 409
/// (no main currency, or no exchange rate), null for everything else.
class StatisticsException implements Exception {
  final int? statusCode;
  final String? message;
  const StatisticsException([this.statusCode, this.message]);
}

class StatisticsRepository {
  final String baseUrl;
  final Future<String?> Function() tokenProvider;
  final http.Client _client;

  StatisticsRepository({
    required this.baseUrl,
    required this.tokenProvider,
    http.Client? client,
  }) : _client = client ?? http.Client();

  static const _timeout = Duration(seconds: 10);

  /// "yyyy-MM", the format the backend wants.
  static String monthText(DateTime month) =>
      '${month.year.toString().padLeft(4, '0')}-'
      '${month.month.toString().padLeft(2, '0')}';

  Future<MonthSummary> getSummary(DateTime month) => _get(
    '/statistics/summary',
    {'month': monthText(month)},
    MonthSummary.fromJson,
  );

  /// Expenses by category and subcategory.
  Future<CategoryBreakdown> getSpending(DateTime month) => _get(
    '/statistics/spending',
    {'month': monthText(month)},
    CategoryBreakdown.fromJson,
  );

  /// Income by category. Needs the new backend endpoint.
  Future<CategoryBreakdown> getIncome(DateTime month) => _get(
    '/statistics/income',
    {'month': monthText(month)},
    CategoryBreakdown.fromJson,
  );

  /// Needs the new backend endpoint.
  Future<YearOverview> getYear(int year) =>
      _get('/statistics/year', {'year': '$year'}, YearOverview.fromJson);

  Future<T> _get<T>(
    String path,
    Map<String, String> query,
    T Function(Map<String, dynamic>) parse,
  ) async {
    final http.Response response;
    try {
      final token = await tokenProvider();
      response = await _client
          .get(
            Uri.parse('$baseUrl$path').replace(queryParameters: query),
            headers: {
              'Accept': 'application/json',
              if (token != null) 'Authorization': 'Bearer $token',
            },
          )
          .timeout(_timeout);
    } catch (e) {
      debugPrint('Statistics request failed: $e');
      throw const StatisticsException();
    }

    if (response.statusCode != 200) {
      throw StatisticsException(
        response.statusCode,
        response.statusCode == 409 ? _messageOf(response.body) : null,
      );
    }
    try {
      return parse(jsonDecode(response.body) as Map<String, dynamic>);
    } catch (e) {
      debugPrint('Statistics answer not understood: $e');
      throw StatisticsException(response.statusCode);
    }
  }

  String? _messageOf(String body) {
    try {
      final json = jsonDecode(body);
      if (json is Map) {
        for (final key in const ['message', 'detail', 'error', 'title']) {
          final value = json[key];
          if (value is String && value.isNotEmpty) return value;
        }
      }
    } catch (_) {}
    return null;
  }
}
