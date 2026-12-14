/*global angular*/
(function () {
    'use strict';

    angular
        .module('simplAdmin.vendors')
        .controller('MessageListCtrl', ['$http', '$sce', 'translateService', MessageListCtrl]);

    function MessageListCtrl($http, $sce, translateService) {
        var vm = this;
        vm.translate = translateService;
        vm.allMessages = [];
        vm.messages = [];
        vm.pageSizeOptions = [10, 20, 50, 100];
        vm.pageSize = 10;
        vm.currentPage = 1;
        vm.totalPages = 1;
        vm.totalItems = 0;
        vm.paginationPages = [1];
        vm.selectAll = false;
        vm.isLoading = false;
        vm.activeMessage = null;

        function escapeHtml(value) {
            return String(value)
                .replace(/&/g, '&amp;')
                .replace(/</g, '&lt;')
                .replace(/>/g, '&gt;')
                .replace(/"/g, '&quot;')
                .replace(/'/g, '&#39;');
        }

        function formatMessageHtml(text) {
            if (!text) {
                return $sce.trustAsHtml('-');
            }
            var escaped = escapeHtml(text);
            var linked = escaped.replace(/(https?:\/\/[^\s<]+|www\.[^\s<]+)/gi, function (match) {
                var href = /^https?:\/\//i.test(match) ? match : 'https://' + match;
                return '<a href="' + href + '" target="_blank" rel="noopener noreferrer" class="messages-inline-link" onclick="event.stopPropagation()">' + match + '</a>';
            });
            return $sce.trustAsHtml(linked);
        }

        function buildPagination(currentPage, totalPages) {
            if (totalPages <= 7) {
                var simplePages = [];
                for (var i = 1; i <= totalPages; i++) {
                    simplePages.push(i);
                }
                return simplePages;
            }

            if (currentPage <= 4) {
                return [1, 2, 3, 4, 5, '...', totalPages];
            }

            if (currentPage >= totalPages - 3) {
                return [1, '...', totalPages - 4, totalPages - 3, totalPages - 2, totalPages - 1, totalPages];
            }

            return [1, '...', currentPage - 1, currentPage, currentPage + 1, '...', totalPages];
        }

        function refreshPage() {
            vm.totalItems = vm.allMessages.length;
            vm.totalPages = Math.max(1, Math.ceil(vm.totalItems / vm.pageSize));
            if (vm.currentPage > vm.totalPages) {
                vm.currentPage = vm.totalPages;
            }
            var start = (vm.currentPage - 1) * vm.pageSize;
            vm.messages = vm.allMessages.slice(start, start + vm.pageSize);
            vm.selectAll = false;
            vm.paginationPages = buildPagination(vm.currentPage, vm.totalPages);
        }

        vm.getShowingStart = function getShowingStart() {
            if (!vm.totalItems) {
                return 0;
            }
            return (vm.currentPage - 1) * vm.pageSize + 1;
        };

        vm.getShowingEnd = function getShowingEnd() {
            if (!vm.totalItems) {
                return 0;
            }
            return Math.min(vm.currentPage * vm.pageSize, vm.totalItems);
        };

        vm.goToPage = function goToPage(page) {
            if (typeof page !== 'number' || page < 1 || page > vm.totalPages || page === vm.currentPage) {
                return;
            }
            vm.currentPage = page;
            refreshPage();
        };

        vm.onPageSizeChange = function onPageSizeChange() {
            vm.pageSize = parseInt(vm.pageSize, 10) || 10;
            vm.currentPage = 1;
            refreshPage();
        };

        vm.openMessageModal = function openMessageModal(message) {
            vm.activeMessage = message;
        };

        vm.closeMessageModal = function closeMessageModal() {
            vm.activeMessage = null;
        };

        vm.toggleSelectAll = function toggleSelectAll() {
            angular.forEach(vm.messages, function (message) {
                message.selected = vm.selectAll;
            });
        };

        vm.onRowSelectChange = function onRowSelectChange() {
            if (!vm.messages.length) {
                vm.selectAll = false;
                return;
            }
            vm.selectAll = vm.messages.every(function (message) {
                return !!message.selected;
            });
        };

        vm.getSelectedMessages = function getSelectedMessages() {
            return vm.messages.filter(function (message) {
                return !!message.selected;
            });
        };

        vm.loadMessages = function loadMessages() {
            vm.isLoading = true;
            $http.get('api/messages')
                .then(function (response) {
                    var items = response.data || [];
                    angular.forEach(items, function (item) {
                        item.contentHtml = formatMessageHtml(item.content);
                    });
                    vm.allMessages = items;
                    vm.currentPage = 1;
                    refreshPage();
                })
                .finally(function () {
                    vm.isLoading = false;
                });
        };

        vm.loadMessages();
    }
})();
