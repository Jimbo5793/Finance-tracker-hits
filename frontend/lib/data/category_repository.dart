import 'dart:convert';

import 'package:http/http.dart' as http;

import '../models/category.dart';
import 'api_errors.dart';

class CategoryLoadException implements Exception {
  const CategoryLoadException();
}

class CreateCategoryException implements Exception {
  /// Field errors from the backend, keys lower-cased ('name', 'icon', ...).
  final Map<String, List<String>> fieldErrors;
  const CreateCategoryException([this.fieldErrors = const {}]);
}

class CreateSubcategoryException implements Exception {
  /// Field errors from the backend, keys lower-cased ('name', 'parentid', 'mandatory').
  final Map<String, List<String>> fieldErrors;
  const CreateSubcategoryException([this.fieldErrors = const {}]);
}

class CategoryChangeException implements Exception {
  final int? statusCode;
  final Map<String, List<String>> fieldErrors;
  final String? message;
  const CategoryChangeException({
    this.statusCode,
    this.fieldErrors = const {},
    this.message,
  });
  bool get isConflict => statusCode == 409;
  bool get isNotFound => statusCode == 404;
}

class CategoryRepository {
  final String baseUrl;
  final Future<String?> Function() tokenProvider;
  final http.Client _client;

  CategoryRepository({
    required this.baseUrl,
    required this.tokenProvider,
    http.Client? client,
  }) : _client = client ?? http.Client();

  /// GET /categories, optionally only "income" or "expense".
  /// Every category comes with its subcategories.
  Future<List<Category>> getCategories({String? kind}) async {
    try {
      final token = await tokenProvider();
      final base = Uri.parse('$baseUrl/categories');
      final uri = kind == null
          ? base
          : base.replace(queryParameters: {'kind': kind});

      final response = await _client
          .get(
            uri,
            headers: {
              'Accept': 'application/json',
              if (token != null) 'Authorization': 'Bearer $token',
            },
          )
          .timeout(const Duration(seconds: 10));

      if (response.statusCode != 200) throw const CategoryLoadException();

      final data = jsonDecode(response.body) as List<dynamic>;
      return data
          .map((e) => Category.fromJson(e as Map<String, dynamic>))
          .toList();
    } on CategoryLoadException {
      rethrow;
    } catch (_) {
      throw const CategoryLoadException();
    }
  }

  /// POST /categories. kind is "expense" or "income".
  /// (The mandatory flag is not sent here any more: it lives on subcategories.)
  Future<Category> createCategory({
    required String name,
    required String icon,
    String kind = 'expense',
  }) async {
    final http.Response response;
    try {
      final token = await tokenProvider();
      response = await _client
          .post(
            Uri.parse('$baseUrl/categories'),
            headers: {
              'Accept': 'application/json',
              'Content-Type': 'application/json',
              if (token != null) 'Authorization': 'Bearer $token',
            },
            body: jsonEncode({'name': name, 'icon': icon, 'kind': kind}),
          )
          .timeout(const Duration(seconds: 10));
    } catch (_) {
      throw const CreateCategoryException();
    }

    if (response.statusCode == 200 || response.statusCode == 201) {
      try {
        return Category.fromJson(
          jsonDecode(response.body) as Map<String, dynamic>,
        );
      } catch (_) {
        throw const CreateCategoryException();
      }
    }
    if (response.statusCode == 400) {
      throw CreateCategoryException(parseFieldErrors(response.body));
    }
    throw const CreateCategoryException();
  }
  
  /// PUT /categories/{id}. The icon is not sent, so it stays as it is.
  Future<void> updateCategory(int id, {required String name}) =>
      _send('PUT', '$baseUrl/categories/$id', {'name': name}, ok: const {200});

  /// DELETE /categories/{id}. 409 when the category has operations
  /// (or subcategories), with the reason in the title.
  Future<void> deleteCategory(int id) =>
      _send('DELETE', '$baseUrl/categories/$id', null, ok: const {200, 204});

  /// PUT /categories/order. [ids] is every category on screen, in the new order.
  Future<void> reorderCategories(List<int> ids) => _send(
    'PUT',
    '$baseUrl/categories/order',
    {'categoryIds': ids},
    ok: const {200},
  );

  Future<void> _send(
    String method,
    String url,
    Map<String, dynamic>? body, {
    required Set<int> ok,
  }) async {
    final http.Response response;
    try {
      final token = await tokenProvider();
      final headers = {
        'Accept': 'application/json',
        if (body != null) 'Content-Type': 'application/json',
        if (token != null) 'Authorization': 'Bearer $token',
      };
      final uri = Uri.parse(url);
      final pending = switch (method) {
        'PUT' => _client.put(uri, headers: headers, body: jsonEncode(body)),
        'DELETE' => _client.delete(uri, headers: headers),
        _ => throw ArgumentError(method),
      };
      response = await pending.timeout(const Duration(seconds: 10));
    } catch (_) {
      throw const CategoryChangeException();
    }

    if (ok.contains(response.statusCode)) return;
    final code = response.statusCode;
    throw CategoryChangeException(
      statusCode: code,
      fieldErrors: code == 400 ? parseFieldErrors(response.body) : const {},
      message: (code == 409 || code == 404) ? parseTitle(response.body) : null,
    );
  }

  /// POST /categories/{parentId}/subcategories.
  /// [mandatory] is only for the subcategories of an expense category: leave it null for income.
  Future<Subcategory> createSubcategory({
    required int parentId,
    required String name,
    bool? mandatory,
  }) async {
    final http.Response response;
    try {
      final token = await tokenProvider();
      response = await _client
          .post(
            Uri.parse('$baseUrl/categories/$parentId/subcategories'),
            headers: {
              'Accept': 'application/json',
              'Content-Type': 'application/json',
              if (token != null) 'Authorization': 'Bearer $token',
            },
            body: jsonEncode({
              'name': name,
              if (mandatory != null) 'mandatory': mandatory,
            }),
          )
          .timeout(const Duration(seconds: 10));
    } catch (_) {
      throw const CreateSubcategoryException();
    }

    if (response.statusCode == 200 || response.statusCode == 201) {
      try {
        return Subcategory.fromJson(
          jsonDecode(response.body) as Map<String, dynamic>,
        );
      } catch (_) {
        throw const CreateSubcategoryException();
      }
    }
    if (response.statusCode == 400) {
      throw CreateSubcategoryException(parseFieldErrors(response.body));
    }
    throw const CreateSubcategoryException();
  }
}
