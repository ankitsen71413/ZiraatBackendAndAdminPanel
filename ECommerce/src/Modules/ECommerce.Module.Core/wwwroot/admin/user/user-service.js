/*global angular*/
(function () {
    angular
        .module('simplAdmin.core')
        .factory('userService', ['$http', userService]);

    function userService($http) {
        var service = {
            getUsers: getUsers,
            getUser: getUser,
            getUserDetails: getUserDetails,
            updateUserDetails: updateUserDetails,
            quickSearchUsers: quickSearchUsers,
            createUser: createUser,
            editUser: editUser,
            deleteUser: deleteUser,
            getRoles: getRoles,
            getVendors: getVendors,
            getCustomerGroups: getCustomerGroups,
            getVendorCoveragePoints: getVendorCoveragePoints,
            createVendorCoveragePoint: createVendorCoveragePoint,
            updateVendorCoveragePoint: updateVendorCoveragePoint,
            updateVendorCoveragePointStatus: updateVendorCoveragePointStatus,
            deleteVendorCoveragePoint: deleteVendorCoveragePoint
        };
        return service;

        function getUsers(params) {
            return $http.post('api/users/grid', params);
        }

        function getUser(id) {
            return $http.get('api/users/' + id);
        }

        function getUserDetails(id) {
            return $http.get('api/users/' + id + '/details');
        }

        function updateUserDetails(id, payload) {
            return $http.put('api/users/' + id + '/details', payload);
        }

        function quickSearchUsers(name) {
            return $http.get('api/users/quick-search/?name=' + name);
        }

        function createUser(user) {
            return $http.post('api/users', user);
        }

        function editUser(user) {
            return $http.put('api/users/' + user.id, user);
        }

        function deleteUser(user) {
            return $http.delete('api/users/' + user.id, null);
        }

        function getRoles() {
            return $http.get('api/roles');
        }

        function getVendors() {
            return $http.get('api/vendors');
        }

        function getCustomerGroups() {
            return $http.get('api/customergroups');
        }

        function getVendorCoveragePoints(vendorId) {
            return $http.get('api/core/vendor-coverage/vendor/' + vendorId);
        }

        function createVendorCoveragePoint(vendorId, payload) {
            return $http.post('api/core/vendor-coverage/vendor/' + vendorId, payload);
        }

        function updateVendorCoveragePoint(vendorId, id, payload) {
            return $http.put('api/core/vendor-coverage/vendor/' + vendorId + '/' + id, payload);
        }

        function updateVendorCoveragePointStatus(vendorId, id, isActive) {
            return $http.patch('api/core/vendor-coverage/vendor/' + vendorId + '/' + id + '/status', { isActive: isActive });
        }

        function deleteVendorCoveragePoint(vendorId, id) {
            return $http.delete('api/core/vendor-coverage/vendor/' + vendorId + '/' + id);
        }
    }
})();
